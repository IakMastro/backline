using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Backline.Api.Tests.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Backline.Api.Tests.Endpoints.Media;

/// EX-02 Part C: validation, JSON and logging (§6.1 AC-11, §6.2 F-06..F-08, §6.3 W-01, W-02).
public sealed class PartC_ValidationTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    // ---------- Must pass ----------

    [Fact]
    public async Task AC11_Json_uses_camelCase_lowercase_enums_and_no_ownerId()
    {
        using var client = CreateClient();
        var created = await CreateAsync(client, GhostReveries());

        var response = await client.GetAsync($"/v1/media/{created["id"]}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadObjectAsync(response);
        Assert.Equal("vinyl", body["format"]?.GetValue<string>());
        Assert.Equal("2026-04-05", body["acquiredOn"]?.GetValue<string>());
        foreach (var (name, _) in body)
        {
            Assert.True(name.Length > 0 && char.IsLower(name[0]) && !name.Contains('_'), $"Property '{name}' is not camelCase.");
        }
        Assert.DoesNotContain(body, p => string.Equals(p.Key, "ownerId", StringComparison.OrdinalIgnoreCase));
    }

    // ---------- Must fail cleanly ----------

    [Fact]
    public async Task F06_Invalid_fields_return_400_validation_problem_and_save_nothing()
    {
        using var client = CreateClient();
        var body = GhostReveries(b =>
        {
            b["title"] = "   ";
            b["artist"] = "";
            b["releaseYear"] = 2101;
        });

        var response = await client.PostAsJsonAsync("/v1/media", body, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await ReadValidationErrorsAsync(response);
        AssertHasError(errors, "title");
        AssertHasError(errors, "artist");
        AssertHasError(errors, "releaseYear");
        Assert.Equal(0L, await CountMediaRowsAsync());
    }

    [Fact]
    public async Task F07_AcquiredOn_in_the_future_returns_400_but_today_is_accepted()
    {
        using var client = CreateClient();

        var tomorrow = await client.PostAsJsonAsync("/v1/media", GhostReveries(b => b["acquiredOn"] = "2026-12-01"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, tomorrow.StatusCode);
        var errors = await ReadValidationErrorsAsync(tomorrow);
        var messages = AssertHasError(errors, "acquiredOn");
        Assert.Contains("Acquired date cannot be in the future.", messages);
        Assert.Equal(0L, await CountMediaRowsAsync());

        var today = await client.PostAsJsonAsync("/v1/media", GhostReveries(b => b["acquiredOn"] = "2026-11-30"), Ct);

        Assert.Equal(HttpStatusCode.Created, today.StatusCode);
    }

    [Fact]
    public async Task F08_Unknown_format_and_malformed_json_return_400_and_save_nothing()
    {
        using var client = CreateClient();

        var cassette = await client.PostAsJsonAsync("/v1/media", GhostReveries(b => b["format"] = "cassette"), Ct);
        using var malformedBody = new StringContent("""{ "format": "cd", """, Encoding.UTF8, "application/json");
        var malformed = await client.PostAsync("/v1/media", malformedBody, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, cassette.StatusCode);
        await ReadProblemAsync(cassette);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        await ReadProblemAsync(malformed);
        Assert.Equal(0L, await CountMediaRowsAsync());
    }

    // ---------- Must warn ----------

    [Fact]
    public async Task W01_Page_size_above_max_is_clamped_and_logged_once()
    {
        using var client = CreateClient();
        await CreateAsync(client, Item("vinyl", "Opeth", "Ghost Reveries"));
        await CreateAsync(client, Item("cd", "Gojira", "Magma"));
        await CreateAsync(client, Item("cd", "Opeth", "Damnation"));
        Factory.Logs.Clear();

        var response = await client.GetAsync("/v1/media?pageSize=500", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await ReadObjectAsync(response);
        Assert.Equal(100, page["pageSize"]!.GetValue<int>());
        Assert.Equal(3, page["items"]!.AsArray().Count);

        var warning = Assert.Single(Warnings(), r => r.Message.Contains("page size", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("Requested page size 500 exceeds the maximum 100; using 100.", warning.Message);
        Assert.Contains(new KeyValuePair<string, string?>("Requested", "500"), warning.StructuredState!);
        Assert.Contains(new KeyValuePair<string, string?>("Max", "100"), warning.StructuredState!);
    }

    [Fact]
    public async Task W02_Cd_released_before_1982_warns_but_vinyl_does_not()
    {
        using var client = CreateClient();
        Factory.Logs.Clear();

        var cd = await client.PostAsJsonAsync("/v1/media", WishYouWereHere("cd"), Ct);
        var vinyl = await client.PostAsJsonAsync("/v1/media", WishYouWereHere("vinyl"), Ct);

        Assert.Equal(HttpStatusCode.Created, cd.StatusCode);
        Assert.Equal(HttpStatusCode.Created, vinyl.StatusCode);
        var warning = Assert.Single(Warnings(), r => r.Message.Contains("has release year", StringComparison.Ordinal));
        Assert.Equal(
            "Cd 'Wish You Were Here' has release year 1975, before the format existed (1982); saved anyway, check the year.",
            warning.Message);
    }

    // ---------- Helpers ----------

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

    private static JsonObject WishYouWereHere(string format) => new()
    {
        ["format"] = format,
        ["title"] = "Wish You Were Here",
        ["artist"] = "Pink Floyd",
        ["releaseYear"] = 1975,
        ["label"] = null,
        ["catalogNumber"] = null,
        ["acquiredOn"] = null,
        ["notes"] = null,
    };

    private IEnumerable<FakeLogRecord> Warnings() =>
        Factory.Logs.GetSnapshot().Where(r => r.Level == LogLevel.Warning);

    private static async Task<JsonObject> CreateAsync(HttpClient client, JsonObject body)
    {
        var response = await client.PostAsJsonAsync("/v1/media", body, Ct);
        Assert.True(
            response.StatusCode == HttpStatusCode.Created,
            $"Setup POST failed with {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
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
        var problem = await ReadObjectAsync(response);
        Assert.Equal((int)response.StatusCode, problem["status"]?.GetValue<int>());
        return problem;
    }

    private static async Task<JsonObject> ReadValidationErrorsAsync(HttpResponseMessage response)
    {
        var problem = await ReadProblemAsync(response);
        return problem["errors"] as JsonObject
               ?? throw new Xunit.Sdk.XunitException($"Expected an 'errors' object in: {problem.ToJsonString()}");
    }

    /// Finds the error entry for a field. Keys are compared case-insensitively (A-12), and a
    /// prefixed key such as "request.Title" also counts. Returns that field's messages.
    private static string[] AssertHasError(JsonObject errors, string field)
    {
        var entry = errors.FirstOrDefault(e =>
            string.Equals(e.Key, field, StringComparison.OrdinalIgnoreCase)
            || e.Key.EndsWith("." + field, StringComparison.OrdinalIgnoreCase));
        Assert.True(entry.Key is not null, $"No validation error for '{field}'. Errors: {errors.ToJsonString()}");
        return [.. entry.Value!.AsArray().Select(m => m!.GetValue<string>())];
    }

    private Task<long> CountMediaRowsAsync() => Postgres.ScalarAsync<long>("SELECT count(*) FROM media_items", Ct);
}
