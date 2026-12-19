using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Backline.Api.Tests.Infrastructure;

namespace Backline.Api.Tests.Endpoints.Artists;

/// EX-04 Part B: media and artists share one artists table through the API (§6.1 AC-08).
/// AC-07 is the whole EX-02 suite, which runs unchanged against the migrated schema.
public sealed class PartB_ArtistsFromMediaApiTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    [Fact]
    public async Task AC08_Media_with_differently_cased_artists_share_one_artist()
    {
        using var client = CreateClient();
        await CreateMediaAsync(client, Item("vinyl", "Opeth", "Ghost Reveries"));
        await CreateMediaAsync(client, Item("cd", "opeth", "Damnation"));

        var media = await GetObjectAsync(client, "/v1/media?search=OPETH");
        var artists = await GetObjectAsync(client, "/v1/artists");

        // Both items found, and both show the stored display name, not the posted "opeth" (rule 3.3.7).
        var items = media["items"]!.AsArray();
        Assert.Equal(
            ["Damnation", "Ghost Reveries"],
            items.Select(i => i!["title"]!.GetValue<string>()).Order(StringComparer.Ordinal));
        Assert.All(items, i => Assert.Equal("Opeth", i!["artist"]!.GetValue<string>()));

        var artist = Assert.Single(artists["items"]!.AsArray())!;
        Assert.Equal("Opeth", artist["name"]!.GetValue<string>());
        Assert.Equal(2, artist["mediaCount"]!.GetValue<int>());
        Assert.Equal(0, artist["concertCount"]!.GetValue<int>());
        Assert.Equal(1, artists["total"]!.GetValue<int>());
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

    private static async Task CreateMediaAsync(HttpClient client, JsonObject body)
    {
        var response = await client.PostAsJsonAsync("/v1/media", body, Ct);
        Assert.True(
            response.StatusCode == HttpStatusCode.Created,
            $"Setup POST failed with {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
    }

    private static async Task<JsonObject> GetObjectAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"GET {url} returned {(int)response.StatusCode}: {text}");
        return JsonNode.Parse(text) as JsonObject
               ?? throw new Xunit.Sdk.XunitException($"Expected a JSON object, got: {text}");
    }
}
