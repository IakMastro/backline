using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Backline.Api.Tests.Infrastructure;

namespace Backline.Api.Tests.Endpoints.Media;

/// EX-02 Part D: auth and OpenAPI (§6.1 AC-12..AC-15, §6.2 F-09..F-11).
public sealed class PartD_AuthTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    // ---------- Must pass ----------

    [Fact]
    public async Task AC12_Other_users_items_behave_like_missing_ones()
    {
        using var alice = CreateClient("alice");
        using var bob = CreateClient("bob");
        var created = await CreateAsync(alice, GhostReveries());
        var url = $"/v1/media/{created["id"]}";

        var get = await bob.GetAsync(url, Ct);
        var put = await bob.PutAsJsonAsync(url, GhostReveries(b => b["notes"] = "Changed by bob"), Ct);
        var delete = await bob.DeleteAsync(url, Ct);
        var list = await bob.GetAsync("/v1/media", Ct);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(0, (await ReadObjectAsync(list))["total"]!.GetValue<int>());

        // No change in the database: alice still sees exactly what she created.
        var unchanged = await alice.GetAsync(url, Ct);
        Assert.Equal(HttpStatusCode.OK, unchanged.StatusCode);
        AssertJsonEqual(created, await ReadObjectAsync(unchanged));
    }

    [Fact]
    public async Task AC13_New_row_is_owned_by_the_token_subject()
    {
        using var client = CreateClient("alice");

        await CreateAsync(client, GhostReveries());

        var owners = await Postgres.ColumnAsync("SELECT owner_id FROM media_items", Ct);
        Assert.Equal(["alice"], owners);
    }

    [Fact]
    public async Task AC14_Health_is_anonymous()
    {
        using var client = CreateClient(sub: null);

        var response = await client.GetAsync("/health", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AC15_OpenApi_document_in_development_describes_media_and_bearer()
    {
        using var client = CreateClient(sub: null);

        var response = await client.GetAsync("/openapi/v1.json", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = await ReadObjectAsync(response);
        var paths = document["paths"]?.AsObject();
        Assert.NotNull(paths);
        Assert.True(paths.ContainsKey("/v1/media"), $"Missing path /v1/media. Paths: {string.Join(", ", paths.Select(p => p.Key))}");
        Assert.True(paths.ContainsKey("/v1/media/{id}"), $"Missing path /v1/media/{{id}}. Paths: {string.Join(", ", paths.Select(p => p.Key))}");
        Assert.NotNull(document["components"]?["schemas"]?["MediaItemResponse"]);
        var bearer = document["components"]?["securitySchemes"]?["Bearer"];
        Assert.True(bearer is not null, $"Missing components.securitySchemes.Bearer. Components: {document["components"]?.ToJsonString()}");
        Assert.Equal("http", bearer["type"]?.GetValue<string>());
        Assert.Equal("bearer", bearer["scheme"]?.GetValue<string>());
    }

    // ---------- Must fail cleanly ----------

    [Fact]
    public async Task F09_Every_media_endpoint_requires_a_token()
    {
        using var alice = CreateClient("alice");
        var created = await CreateAsync(alice, GhostReveries());
        var url = $"/v1/media/{created["id"]}";
        using var anonymous = CreateClient(sub: null);

        var list = await anonymous.GetAsync("/v1/media", Ct);
        var get = await anonymous.GetAsync(url, Ct);
        var post = await anonymous.PostAsJsonAsync("/v1/media", GhostReveries(b => b["title"] = "Damnation"), Ct);
        var put = await anonymous.PutAsJsonAsync(url, GhostReveries(b => b["notes"] = "Changed anonymously"), Ct);
        var delete = await anonymous.DeleteAsync(url, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, get.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, post.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, put.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, delete.StatusCode);

        Assert.Equal(1L, await Postgres.ScalarAsync<long>("SELECT count(*) FROM media_items", Ct));
        var unchanged = await alice.GetAsync(url, Ct);
        AssertJsonEqual(created, await ReadObjectAsync(unchanged));
    }

    [Theory]
    [InlineData("wrong signing key")]
    [InlineData("wrong audience")]
    [InlineData("expired")]
    public async Task F10_Invalid_tokens_return_401(string problem)
    {
        var token = problem switch
        {
            "wrong signing key" => TestTokens.Create("alice", signingKey: TestTokens.NewKey()),
            "wrong audience" => TestTokens.Create("alice", audience: "not-backline"),
            "expired" => TestTokens.Create("alice", expires: DateTimeOffset.UtcNow.AddHours(-1)),
            _ => throw new ArgumentOutOfRangeException(nameof(problem)),
        };
        using var client = CreateClient(sub: null);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync("/v1/media", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task F11_OpenApi_is_not_served_outside_development()
    {
        await using var production = new BacklineApiFactory(Postgres.ConnectionString, environment: "Production");
        using var client = production.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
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

    private static void AssertJsonEqual(JsonNode expected, JsonNode actual) =>
        Assert.True(JsonNode.DeepEquals(expected, actual), $"JSON differs.\nExpected: {expected.ToJsonString()}\nActual:   {actual.ToJsonString()}");
}
