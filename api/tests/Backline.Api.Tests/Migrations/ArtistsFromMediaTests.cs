using Backline.Api.Infrastructure.Text;
using Backline.Api.Tests.Infrastructure;

namespace Backline.Api.Tests.Migrations;

/// EX-04 Part B: the ArtistsFromMedia data migration, up and down (§6.1 AC-04..AC-06).
/// Each test runs on a database of its own (MigrationDatabase), starting at InitialMedia with rows
/// inserted by raw SQL, because that's the only way to have "old" data the migration must carry over.
public sealed class ArtistsFromMediaTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const string InitialMedia = "InitialMedia";
    private const string ArtistsFromMedia = "ArtistsFromMedia";

    private static readonly DateTimeOffset Day = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private MigrationDatabase? _db;

    private MigrationDatabase Db => _db ?? throw new InvalidOperationException("Created in InitializeAsync.");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _db = await MigrationDatabase.CreateAsync(postgres, Ct);
        await Db.MigrateToAsync(InitialMedia, Ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (_db is not null)
        {
            await _db.DisposeAsync();
        }
    }

    // ---------- Must pass ----------

    [Fact]
    public async Task AC04_Up_creates_one_artist_per_owner_and_normalised_name_and_links_every_row()
    {
        await SeedAc04Async();

        await Db.MigrateToAsync(ArtistsFromMedia, Ct);

        var artists = await Db.ColumnAsync("SELECT owner_id || '|' || name FROM artists", Ct);
        Assert.Equal(
            ["alice|Björk", "alice|Opeth", "alice|Κύτταρο Band", "bob|Opeth"],
            artists.Order(StringComparer.Ordinal));

        // Every row has an artist, and it's its own owner's artist (alice's Opeth is not bob's Opeth).
        Assert.Equal(5L, await Db.ScalarAsync<long>("SELECT count(*) FROM media_items", Ct));
        Assert.Equal(5L, await Db.ScalarAsync<long>(
            "SELECT count(*) FROM media_items m JOIN artists a ON a.id = m.artist_id AND a.owner_id = m.owner_id", Ct));

        // "Opeth" and "opeth" are one artist for alice.
        Assert.Equal(1L, await Db.ScalarAsync<long>(
            "SELECT count(DISTINCT artist_id) FROM media_items WHERE owner_id = 'alice' AND title IN ('Ghost Reveries', 'Damnation')", Ct));
    }

    [Fact]
    public async Task AC05_Down_restores_artist_text_from_the_display_name_without_losing_rows()
    {
        await SeedAc04Async();
        await Db.MigrateToAsync(ArtistsFromMedia, Ct);

        await Db.MigrateToAsync(InitialMedia, Ct);

        var columns = await Db.ColumnAsync(
            "SELECT column_name FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'media_items'", Ct);
        Assert.Contains("artist", columns);
        Assert.DoesNotContain("artist_id", columns);

        // alice's "opeth" comes back as "Opeth": the display name. A documented loss.
        var rows = await Db.ColumnAsync("SELECT owner_id || '|' || artist FROM media_items", Ct);
        Assert.Equal(
            ["alice|Björk", "alice|Opeth", "alice|Opeth", "alice|Κύτταρο Band", "bob|Opeth"],
            rows.Order(StringComparer.Ordinal));

        // InitialMedia has artist as NOT NULL varchar(200), so Down must restore that too (rule 3.3.5).
        Assert.Equal("NO varchar 200", await Db.ScalarAsync<string>(
            """
            SELECT is_nullable || ' ' || udt_name || ' ' || character_maximum_length FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'media_items' AND column_name = 'artist'
            """, Ct));

        Assert.True(await Db.ScalarAsync<bool>("SELECT to_regclass('public.artists') IS NULL", Ct), "The artists table should be gone.");

        // Down reverses Up (rule 3.3.5), so the EX-02 unique index is back.
        var indexes = await Db.ColumnAsync(
            "SELECT indexdef FROM pg_indexes WHERE schemaname = 'public' AND tablename = 'media_items'", Ct);
        Assert.True(
            indexes.Any(d => d.StartsWith("CREATE UNIQUE INDEX", StringComparison.Ordinal)
                             && d.Contains("(owner_id, format, artist, title, release_year)", StringComparison.Ordinal)
                             && d.Contains("NULLS NOT DISTINCT", StringComparison.Ordinal)),
            "Expected the EX-02 unique index back. Found:\n" + string.Join("\n", indexes));
    }

    /// The AC-01 inputs a media artist can hold (not null or blank), plus the AC-06 extras.
    public static TheoryData<string> SqlAndCSharpCases => new()
    {
        "  Κύτταρο ", "ΚΥΤΤΑΡΟ", "Motörhead", "Sigur   Rós", "Ημισκούμπρια", "ΟΔΥΣΣΕΑΣ", "Οδυσσέας", "Λunatics",
        "Πλατεία Νερού", "Sigur Rós", "Mötley Crüe",
    };

    [Theory]
    [MemberData(nameof(SqlAndCSharpCases))]
    public async Task AC06_Sql_backfill_and_SearchText_Normalize_agree(string artist)
    {
        await InsertMediaAsync("alice", artist, "Some Album", Day);

        await Db.MigrateToAsync(ArtistsFromMedia, Ct);

        var searchName = await Db.ScalarAsync<string>("SELECT search_name FROM artists", Ct);
        Assert.Equal(SearchText.Normalize(artist), searchName);
    }

    // ---------- Helpers ----------

    /// The AC-04 rows. "opeth" (11:00) is inserted before "Opeth" (10:00) on purpose: the display name
    /// must come from the earliest-created row, not from whichever row the database happens to read first.
    private async Task SeedAc04Async()
    {
        await InsertMediaAsync("alice", "opeth", "Damnation", Day.AddHours(11));
        await InsertMediaAsync("alice", "Opeth", "Ghost Reveries", Day.AddHours(10));
        await InsertMediaAsync("alice", "Björk", "Homogenic", Day.AddHours(10.5));
        await InsertMediaAsync("alice", "Κύτταρο Band", "Live", Day.AddHours(10.75));
        await InsertMediaAsync("bob", "Opeth", "Blackwater Park", Day.AddHours(9));
    }

    /// A media row in the InitialMedia schema (artist as text), bypassing the API.
    private Task InsertMediaAsync(string owner, string artist, string title, DateTimeOffset createdAt) =>
        Db.ExecuteAsync(
            """
            INSERT INTO media_items (id, owner_id, format, title, artist, created_at, updated_at)
            VALUES (@id, @owner, 'vinyl', @title, @artist, @createdAt, @createdAt)
            """,
            Ct,
            ("id", Guid.CreateVersion7()), ("owner", owner), ("title", title), ("artist", artist), ("createdAt", createdAt));
}
