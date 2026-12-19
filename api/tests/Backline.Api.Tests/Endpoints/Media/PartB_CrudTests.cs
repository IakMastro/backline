using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Backline.Api.Tests.Infrastructure;

namespace Backline.Api.Tests.Endpoints.Media;

/// EX-02 Part B: CRUD with EF Core (§6.1 AC-04..AC-10, §6.2 F-03..F-05).
/// Bodies are compared as JSON, so these tests check the wire format, not C# types.
public sealed class PartB_CrudTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    // ---------- Must pass ----------

    [Fact]
    public async Task AC04_Post_creates_item_with_location_and_v7_id()
    {
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync("/v1/media", GhostReveries(), Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadObjectAsync(response);
        var id = body["id"]!.GetValue<string>();
        Assert.Equal($"/v1/media/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal(7, Guid.Parse(id).Version);
        AssertJsonEqual(ExpectedResponse(GhostReveries(), id, "2026-11-30T10:00:00+00:00", "2026-11-30T10:00:00+00:00"), body);
    }

    [Fact]
    public async Task AC05_Get_by_id_returns_the_created_item()
    {
        using var client = CreateClient();
        var created = await CreateAsync(client, GhostReveries());

        var response = await client.GetAsync($"/v1/media/{created["id"]}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertJsonEqual(created, await ReadObjectAsync(response));
    }

    [Fact]
    public async Task AC06_List_is_ordered_by_artist_then_title_and_paged()
    {
        using var client = CreateClient();
        await SeedFiveAsync(client);

        var page = await GetPageAsync(client, "/v1/media?page=2&pageSize=2");

        Assert.Equal(["Gojira/Magma", "Opeth/Damnation"], ArtistTitles(page));
        Assert.Equal(2, page["page"]!.GetValue<int>());
        Assert.Equal(2, page["pageSize"]!.GetValue<int>());
        Assert.Equal(5, page["total"]!.GetValue<int>());
    }

    [Fact]
    public async Task AC07_List_filters_by_format_and_searches_case_insensitively()
    {
        using var client = CreateClient();
        await SeedFiveAsync(client);

        var cds = await GetPageAsync(client, "/v1/media?format=cd");
        var opeth = await GetPageAsync(client, "/v1/media?search=OPETH");

        Assert.Equal(["Gojira/Magma", "Opeth/Damnation"], ArtistTitles(cds));
        Assert.Equal(2, cds["total"]!.GetValue<int>());
        Assert.Equal(["Opeth/Damnation", "Opeth/Ghost Reveries"], ArtistTitles(opeth));
        Assert.Equal(2, opeth["total"]!.GetValue<int>());
    }

    [Fact]
    public async Task AC08_Put_replaces_fields_and_bumps_updatedAt_only()
    {
        using var client = CreateClient();
        var created = await CreateAsync(client, GhostReveries());
        Factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));

        var response = await client.PutAsJsonAsync(
            $"/v1/media/{created["id"]}", GhostReveries(b => b["notes"] = "Signed"), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadObjectAsync(response);
        Assert.Equal("Signed", body["notes"]?.GetValue<string>());
        Assert.Equal("2026-12-01T09:00:00+00:00", body["updatedAt"]?.GetValue<string>());
        Assert.Equal(created["createdAt"]!.GetValue<string>(), body["createdAt"]?.GetValue<string>());
        Assert.Equal(created["id"]!.GetValue<string>(), body["id"]?.GetValue<string>());
    }

    [Fact]
    public async Task AC09_Delete_returns_204_then_get_returns_404()
    {
        using var client = CreateClient();
        var created = await CreateAsync(client, GhostReveries());

        var delete = await client.DeleteAsync($"/v1/media/{created["id"]}", Ct);
        var get = await client.GetAsync($"/v1/media/{created["id"]}", Ct);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    [Fact]
    public async Task AC10_Schema_is_snake_case_with_initial_migration_and_unique_index()
    {
        var columns = await Postgres.ColumnAsync(
            "SELECT column_name FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'media_items'",
            Ct);
        string[] expected =
        [
            "id", "owner_id", "format", "title", "artist_id", "release_year", "label",
            "catalog_number", "acquired_on", "notes", "created_at", "updated_at",
        ];
        Assert.Equal(expected.Order(), columns.Order());

        // The snake_case convention renames the history table's columns too (MigrationId → migration_id).
        var migrations = await Postgres.ColumnAsync("""SELECT migration_id FROM "__EFMigrationsHistory" """, Ct);
        Assert.Contains(migrations, m => m.EndsWith("_InitialMedia", StringComparison.Ordinal));

        var indexes = await Postgres.ColumnAsync(
            "SELECT indexdef FROM pg_indexes WHERE schemaname = 'public' AND tablename = 'media_items'", Ct);
        Assert.True(
            indexes.Any(d => d.StartsWith("CREATE UNIQUE INDEX", StringComparison.Ordinal)
                             && d.Contains("(owner_id, format, artist_id, title, release_year)", StringComparison.Ordinal)
                             && d.Contains("NULLS NOT DISTINCT", StringComparison.Ordinal)),
            "Expected a unique index on (owner_id, format, artist_id, title, release_year) NULLS NOT DISTINCT. Found:\n"
            + string.Join("\n", indexes));
    }

    // ---------- Must fail cleanly ----------

    [Fact]
    public async Task F03_Get_unknown_id_returns_404_problem_details()
    {
        using var client = CreateClient();
        var id = Guid.CreateVersion7();

        var response = await client.GetAsync($"/v1/media/{id}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await ReadProblemAsync(response);
        Assert.Equal("Media item not found", problem["title"]?.GetValue<string>());
        Assert.Equal($"No media item with id '{id}'.", problem["detail"]?.GetValue<string>());
    }

    [Fact]
    public async Task F04_Put_and_delete_unknown_id_return_404_and_change_nothing()
    {
        using var client = CreateClient();
        var id = Guid.CreateVersion7();

        var put = await client.PutAsJsonAsync($"/v1/media/{id}", GhostReveries(), Ct);
        var delete = await client.DeleteAsync($"/v1/media/{id}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        await ReadProblemAsync(put);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        await ReadProblemAsync(delete);
        Assert.Equal(0L, await CountMediaRowsAsync());
    }

    [Fact]
    public async Task F05_Duplicates_return_409_including_when_release_year_is_null()
    {
        using var client = CreateClient();
        await CreateAsync(client, GhostReveries());

        var duplicate = await client.PostAsJsonAsync("/v1/media", GhostReveries(), Ct);

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var problem = await ReadProblemAsync(duplicate);
        Assert.Equal("Duplicate media item", problem["title"]?.GetValue<string>());
        Assert.Equal("You already have this vinyl: Opeth – Ghost Reveries (2005).", problem["detail"]?.GetValue<string>());

        var noYear1 = await client.PostAsJsonAsync("/v1/media", GhostReveries(b => b["releaseYear"] = null), Ct);
        var noYear2 = await client.PostAsJsonAsync("/v1/media", GhostReveries(b => b["releaseYear"] = null), Ct);

        Assert.Equal(HttpStatusCode.Created, noYear1.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, noYear2.StatusCode);
        var noYearProblem = await ReadProblemAsync(noYear2);
        Assert.Equal("You already have this vinyl: Opeth – Ghost Reveries (no year).", noYearProblem["detail"]?.GetValue<string>());
        Assert.Equal(2L, await CountMediaRowsAsync());
    }

    // ---------- Helpers ----------

    /// The §3.5 request body, optionally changed.
    private static JsonObject GhostReveries(Action<JsonObject>? change = null)
    {
        var body = new JsonObject
        {
            ["format"] = "vinyl",
            ["title"] = "Ghost Reveries",
            ["artist"] = "Opeth",
            ["releaseYear"] = 2005,
            ["label"] = "Roadrunner",
            ["catalogNumber"] = "RR 8123-1",
            ["acquiredOn"] = "2026-04-05",
            ["notes"] = null,
        };
        change?.Invoke(body);
        return body;
    }

    private static JsonObject Item(string format, string artist, string title) => new()
    {
        ["format"] = format,
        ["title"] = title,
        ["artist"] = artist,
        ["releaseYear"] = null,
        ["label"] = null,
        ["catalogNumber"] = null,
        ["acquiredOn"] = null,
        ["notes"] = null,
    };

    /// The AC-06 items; only Gojira/Magma and Opeth/Damnation are CDs (AC-07).
    private async Task SeedFiveAsync(HttpClient client)
    {
        await CreateAsync(client, Item("vinyl", "Opeth", "Ghost Reveries"));
        await CreateAsync(client, Item("cd", "Gojira", "Magma"));
        await CreateAsync(client, Item("cd", "Opeth", "Damnation"));
        await CreateAsync(client, Item("vinyl", "Anathema", "Alternative 4"));
        await CreateAsync(client, Item("vinyl", "Gojira", "Fortitude"));
    }

    private static JsonObject ExpectedResponse(JsonObject request, string id, string createdAt, string updatedAt)
    {
        var expected = (JsonObject)request.DeepClone();
        expected["id"] = id;
        expected["createdAt"] = createdAt;
        expected["updatedAt"] = updatedAt;
        return expected;
    }

    private static async Task<JsonObject> CreateAsync(HttpClient client, JsonObject body)
    {
        var response = await client.PostAsJsonAsync("/v1/media", body, Ct);
        Assert.True(
            response.StatusCode == HttpStatusCode.Created,
            $"Setup POST failed with {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
        return await ReadObjectAsync(response);
    }

    private static async Task<JsonObject> GetPageAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadObjectAsync(response);
    }

    private static string[] ArtistTitles(JsonObject page) =>
        [.. page["items"]!.AsArray().Select(i => $"{i!["artist"]!.GetValue<string>()}/{i["title"]!.GetValue<string>()}")];

    private static async Task<JsonObject> ReadObjectAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        return JsonNode.Parse(text) as JsonObject
               ?? throw new Xunit.Sdk.XunitException($"Expected a JSON object, got: {text}");
    }

    private static async Task<JsonObject> ReadProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await ReadObjectAsync(response);
        Assert.Equal((int)response.StatusCode, problem["status"]?.GetValue<int>());
        return problem;
    }

    private static void AssertJsonEqual(JsonNode expected, JsonNode actual) =>
        Assert.True(JsonNode.DeepEquals(expected, actual), $"JSON differs.\nExpected: {expected.ToJsonString()}\nActual:   {actual.ToJsonString()}");

    private Task<long> CountMediaRowsAsync() => Postgres.ScalarAsync<long>("SELECT count(*) FROM media_items", Ct);
}
