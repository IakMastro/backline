using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Backline.Api.Tests.Infrastructure;
using Npgsql;

namespace Backline.Api.Tests.Features.Concerts;

/// EX-04 Part C: venues, concerts and the lineup (§6.1 AC-09..AC-13, §6.2 F-02..F-06).
/// F-01 (an artist listed twice) is not here: it's one of the two ✍ tests.
public sealed class PartC_ConcertTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    private const string Now = "2026-12-10T12:00:00+00:00";

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        Factory.Clock.SetUtcNow(DateTimeOffset.Parse(Now, System.Globalization.CultureInfo.InvariantCulture));
    }

    // ---------- Must pass ----------

    [Fact]
    public async Task AC09_Post_creates_concert_with_venue_and_lineup_in_billing_order()
    {
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync("/v1/concerts", CrushTheWorld(), Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadObjectAsync(response);
        var id = Text(body, "id");
        Assert.Equal($"/v1/concerts/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal(7, Guid.Parse(id).Version);
        Assert.Equal("Crush the World Tour", Text(body, "title"));
        Assert.Equal("2024-06-14", Text(body, "date"));
        Assert.Equal("Πλατεία Νερού", Text(body["venue"]!, "name"));
        Assert.Equal("Athens", Text(body["venue"]!, "city"));
        Assert.Equal("Release Athens", Text(body, "promoter"));
        Assert.Equal(4, body["rating"]!.GetValue<int>());
        Assert.True(body.ContainsKey("notes") && body["notes"] is null, "notes should be present and null.");
        Assert.Equal(["Megadeth", "Blind Guardian", "Grand Magus"], ArtistNames(body));
        Assert.Equal(Now, Text(body, "createdAt"));
        Assert.Equal(Now, Text(body, "updatedAt"));
        Assert.False(body.ContainsKey("ownerId"), "ownerId must not be exposed.");

        await AssertRowCountsAsync(concerts: 1, venues: 1, artists: 3);
        Assert.Equal(["1 Megadeth", "2 Blind Guardian", "3 Grand Magus"], await LineupRowsAsync(id));

        // GET by id returns the same concert as POST did.
        var fetched = await GetObjectAsync(client, $"/v1/concerts/{id}");
        Assert.True(JsonNode.DeepEquals(body, fetched), $"GET differs from POST.\nPOST: {body.ToJsonString()}\nGET:  {fetched.ToJsonString()}");
    }

    [Fact]
    public async Task AC10_Second_concert_reuses_venue_and_artist_by_normalised_name()
    {
        using var client = CreateClient();
        var first = await CreateAsync(client, CrushTheWorld());

        var second = await CreateAsync(client, SecondConcert());

        Assert.Equal(Text(first["venue"]!, "id"), Text(second["venue"]!, "id"));
        Assert.Equal("Πλατεία Νερού", Text(second["venue"]!, "name"));
        Assert.Equal(["Megadeth", "Sepultura"], ArtistNames(second));
        Assert.Equal(Text(first["artists"]![0]!, "id"), Text(second["artists"]![0]!, "id"));
        await AssertRowCountsAsync(concerts: 2, venues: 1, artists: 4);
    }

    [Fact]
    public async Task AC11_Put_replaces_fields_and_the_whole_lineup()
    {
        using var client = CreateClient();
        var created = await CreateAsync(client, CrushTheWorld());
        var id = Text(created, "id");
        Factory.Clock.Advance(TimeSpan.FromHours(1));

        var response = await client.PutAsJsonAsync($"/v1/concerts/{id}", CrushTheWorld(b =>
        {
            b["artists"] = new JsonArray("Grand Magus", "Megadeth");
            b["rating"] = 5;
        }), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadObjectAsync(response);
        Assert.Equal(["Grand Magus", "Megadeth"], ArtistNames(body));
        Assert.Equal(5, body["rating"]!.GetValue<int>());
        Assert.Equal(Now, Text(body, "createdAt"));
        Assert.Equal("2026-12-10T13:00:00+00:00", Text(body, "updatedAt"));

        Assert.Equal(["1 Grand Magus", "2 Megadeth"], await LineupRowsAsync(id));
        // Blind Guardian is unlinked, not deleted.
        Assert.Equal(1L, await Postgres.ScalarAsync<long>("SELECT count(*) FROM artists WHERE name = 'Blind Guardian'", Ct));
        await AssertRowCountsAsync(concerts: 1, venues: 1, artists: 3);
    }

    /// Rule 3.3.12. The new date + venue is free, but old date + new venue is taken: PUT must never save that half-way state.
    [Fact]
    public async Task AC11_Put_can_change_date_and_venue_together()
    {
        using var client = CreateClient();
        var id = Text(await CreateAsync(client, Concert("A", "2025-01-01", "Fuzz Club", "Opeth")), "id");
        await CreateAsync(client, Concert("B", "2025-01-01", "Gagarin 205", "Haken"));

        var response = await client.PutAsJsonAsync($"/v1/concerts/{id}", Concert("A", "2025-02-02", "Gagarin 205", "Opeth"), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stored = await GetObjectAsync(client, $"/v1/concerts/{id}");
        Assert.Equal("2025-02-02", Text(stored, "date"));
        Assert.Equal("Gagarin 205", Text(stored["venue"]!, "name"));
    }

    [Fact]
    public async Task AC12_Delete_removes_concert_and_lineup_but_keeps_venue_and_artists()
    {
        using var client = CreateClient();
        var id = Text(await CreateAsync(client, CrushTheWorld()), "id");

        var deleted = await client.DeleteAsync($"/v1/concerts/{id}", Ct);
        var fetched = await client.GetAsync($"/v1/concerts/{id}", Ct);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, fetched.StatusCode);
        Assert.Equal(0L, await Postgres.ScalarAsync<long>("SELECT count(*) FROM concert_artists", Ct));
        await AssertRowCountsAsync(concerts: 0, venues: 1, artists: 3);
    }

    /// Rule 3.3.14. One pair of requests may happen not to overlap, so the race is run ten times, each with a new artist.
    [Fact]
    public async Task AC13_Concurrent_requests_for_the_same_new_artist_create_one_row()
    {
        using var client = CreateClient();

        for (var round = 1; round <= 10; round++)
        {
            var artist = $"Gojira {round}";
            var date = $"2025-01-{round:00}";

            var responses = await Task.WhenAll(
                client.PostAsJsonAsync("/v1/concerts", Concert("Race A", date, "Gagarin 205", artist), Ct),
                client.PostAsJsonAsync("/v1/concerts", Concert("Race B", date, "Fuzz Club", artist), Ct));

            foreach (var response in responses)
            {
                Assert.True(
                    response.StatusCode == HttpStatusCode.Created,
                    $"Round {round}: expected 201, got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
            }
            Assert.Equal(1L, await Postgres.ScalarAsync<long>($"SELECT count(*) FROM artists WHERE name = '{artist}'", Ct));
        }

        await AssertRowCountsAsync(concerts: 20, venues: 2, artists: 10);
    }

    // ---------- Must fail cleanly ----------

    [Fact]
    public async Task F02_Same_date_and_venue_returns_409_and_leaves_nothing_behind()
    {
        using var client = CreateClient();
        await CreateAsync(client, CrushTheWorld());

        // "Rotting Christ" would be a new artist: it must not survive the failed request (rule 3.3.13).
        var response = await client.PostAsJsonAsync(
            "/v1/concerts", Concert("Another title", "2024-06-14", "πλατεια νερου", "Rotting Christ"), Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await ReadProblemAsync(response);
        Assert.Equal("Duplicate concert", Text(problem, "title"));
        Assert.Equal("You already have a concert at Πλατεία Νερού on 2024-06-14.", Text(problem, "detail"));
        await AssertRowCountsAsync(concerts: 1, venues: 1, artists: 3);
    }

    [Theory]
    [InlineData("rating 0")]
    [InlineData("rating 6")]
    [InlineData("no artists")]
    [InlineData("21 artists")]
    [InlineData("blank venue")]
    [InlineData("empty title")]
    public async Task F03_Invalid_fields_return_400_validation_problem_and_save_nothing(string problem)
    {
        using var client = CreateClient();
        var body = CrushTheWorld(b =>
        {
            switch (problem)
            {
                case "rating 0": b["rating"] = 0; break;
                case "rating 6": b["rating"] = 6; break;
                case "no artists": b["artists"] = new JsonArray(); break;
                case "21 artists": b["artists"] = new JsonArray([.. Enumerable.Range(1, 21).Select(i => JsonValue.Create($"Artist {i}"))]); break;
                case "blank venue": b["venue"] = "  "; break;
                case "empty title": b["title"] = ""; break;
                default: throw new ArgumentOutOfRangeException(nameof(problem), problem, "Unknown case.");
            }
        });

        var response = await client.PostAsJsonAsync("/v1/concerts", body, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull((await ReadProblemAsync(response))["errors"]);
        await AssertRowCountsAsync(concerts: 0, venues: 0, artists: 0);
    }

    [Fact]
    public async Task F04_Database_rejects_a_rating_outside_1_to_5()
    {
        var venueId = Guid.CreateVersion7();
        await Postgres.ExecuteAsync(
            "INSERT INTO venues (id, owner_id, name, search_name) VALUES (@id, 'alice', 'Fuzz Club', 'fuzz club')", Ct, ("id", venueId));

        var exception = await Assert.ThrowsAsync<PostgresException>(() => Postgres.ExecuteAsync(
            """
            INSERT INTO concerts (id, owner_id, title, date, venue_id, rating, created_at, updated_at)
            VALUES (@id, 'alice', 'Too good', '2025-01-01', @venueId, 9, now(), now())
            """,
            Ct,
            ("id", Guid.CreateVersion7()), ("venueId", venueId)));

        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
    }

    [Fact]
    public async Task F05_Other_users_concerts_behave_like_missing_ones()
    {
        using var alice = CreateClient();
        using var bob = CreateClient("bob");
        var created = await CreateAsync(alice, CrushTheWorld());
        var url = $"/v1/concerts/{Text(created, "id")}";

        var get = await bob.GetAsync(url, Ct);
        var put = await bob.PutAsJsonAsync(url, CrushTheWorld(b => b["title"] = "Bob was here"), Ct);
        var delete = await bob.DeleteAsync(url, Ct);
        var list = await GetObjectAsync(bob, "/v1/concerts");

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Empty(list["items"]!.AsArray());
        Assert.Equal(0, list["total"]!.GetValue<int>());

        // Nothing changed for alice, and bob's PUT left no venue or artists of his own.
        Assert.True(JsonNode.DeepEquals(created, await GetObjectAsync(alice, url)), "alice's concert should be unchanged.");
        await AssertRowCountsAsync(concerts: 1, venues: 1, artists: 3);
    }

    [Fact]
    public async Task F06_Database_refuses_to_delete_an_artist_that_media_uses()
    {
        using var client = CreateClient();
        var created = await client.PostAsJsonAsync(
            "/v1/media", new JsonObject { ["format"] = "vinyl", ["title"] = "Ghost Reveries", ["artist"] = "Opeth" }, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => Postgres.ExecuteAsync("DELETE FROM artists WHERE name = 'Opeth'", Ct));

        // Postgres reports ON DELETE RESTRICT as 23001 (restrict_violation) from version 18 on, 23503 before.
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, exception.SqlState);
        Assert.Equal(1L, await Postgres.ScalarAsync<long>("SELECT count(*) FROM media_items", Ct));
    }

    // ---------- Helpers ----------

    /// The first §3.5 request.
    private static JsonObject CrushTheWorld(Action<JsonObject>? change = null)
    {
        var body = new JsonObject
        {
            ["title"] = "Crush the World Tour",
            ["date"] = "2024-06-14",
            ["venue"] = "Πλατεία Νερού",
            ["city"] = "Athens",
            ["promoter"] = "Release Athens",
            ["rating"] = 4,
            ["notes"] = null,
            ["artists"] = new JsonArray("Megadeth", "Blind Guardian", "Grand Magus"),
        };
        change?.Invoke(body);
        return body;
    }

    /// The second §3.5 request: the same venue and Megadeth, both spelled differently.
    private static JsonObject SecondConcert() => Concert("Second night", "2025-07-23", "ΠΛΑΤΕΙΑ ΝΕΡΟΥ", "megadeth", "Sepultura");

    private static JsonObject Concert(string title, string date, string venue, params string[] artists) => new()
    {
        ["title"] = title,
        ["date"] = date,
        ["venue"] = venue,
        ["city"] = null,
        ["promoter"] = null,
        ["rating"] = 4,
        ["notes"] = null,
        ["artists"] = new JsonArray([.. artists.Select(a => JsonValue.Create(a))]),
    };

    private static async Task<JsonObject> CreateAsync(HttpClient client, JsonObject body)
    {
        var response = await client.PostAsJsonAsync("/v1/concerts", body, Ct);
        Assert.True(
            response.StatusCode == HttpStatusCode.Created,
            $"Setup POST failed with {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
        return await ReadObjectAsync(response);
    }

    private static async Task<JsonObject> GetObjectAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"GET {url} returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
        return await ReadObjectAsync(response);
    }

    private static async Task<JsonObject> ReadObjectAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        return JsonNode.Parse(text) as JsonObject
               ?? throw new Xunit.Sdk.XunitException($"Expected a JSON object, got: {text}");
    }

    private static async Task<JsonObject> ReadProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return await ReadObjectAsync(response);
    }

    private static string Text(JsonNode node, string property) =>
        node[property]?.GetValue<string>()
        ?? throw new Xunit.Sdk.XunitException($"Expected a '{property}' value in: {node.ToJsonString()}");

    private static string[] ArtistNames(JsonObject concert) =>
        [.. concert["artists"]!.AsArray().Select(a => Text(a!, "name"))];

    /// The stored lineup as "billing_order name", in billing order.
    private Task<List<string>> LineupRowsAsync(string concertId) => Postgres.ColumnAsync(
        $"""
        SELECT ca.billing_order || ' ' || a.name FROM concert_artists ca JOIN artists a ON a.id = ca.artist_id
        WHERE ca.concert_id = '{Guid.Parse(concertId)}' ORDER BY ca.billing_order
        """, Ct);

    private async Task AssertRowCountsAsync(int concerts, int venues, int artists)
    {
        var counts = await Postgres.ScalarAsync<string>(
            """
            SELECT 'concerts=' || (SELECT count(*) FROM concerts) || ' venues=' || (SELECT count(*) FROM venues)
                   || ' artists=' || (SELECT count(*) FROM artists)
            """, Ct);
        Assert.Equal($"concerts={concerts} venues={venues} artists={artists}", counts);
    }
}
