using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Backline.Api.Tests.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Backline.Api.Tests.Endpoints.Concerts;

/// EX-04 Part D: filters, summaries, number of SQL commands and warnings (§6.1 AC-14, AC-15, AC-17, §6.3 W-01, W-02).
/// AC-16 (GET /v1/venues) is not here yet: it's one of the two ✍ tests. SeedAsync creates its data.
public sealed class PartD_SearchTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    // ---------- GET /v1/concerts ----------

    [Theory]
    [InlineData("", "2026-05-23", "2025-07-23", "2025-01-04", "2024-06-14")]
    [InlineData("?search=κυτταρο", "2025-01-04")]
    [InlineData("?artist=MEGADETH", "2024-06-14")]
    [InlineData("?venue=πλατεια νερου", "2025-07-23", "2024-06-14")]
    [InlineData("?year=2025&minRating=5", "2025-07-23")]
    public async Task AC14_Filters_return_the_matching_concerts_newest_first(string query, params string[] expectedDates)
    {
        using var client = CreateClient();
        await SeedAsync(client);

        await AssertDatesAsync(client, query, expectedDates);
    }

    /// Rule 3.3.15, beyond the AC-14 examples.
    [Theory]
    [InlineData("?search=IRON NIGHT", "2026-05-23")] // the title, in another case
    [InlineData("?search=guard", "2024-06-14")] // part of an artist that isn't the headliner
    [InlineData("?search=a", "2026-05-23", "2025-07-23", "2024-06-14")] // two artists of one concert match: still listed once
    [InlineData("?search=nothing like this")]
    [InlineData("?artist=mega")] // artist is the whole name, not a part of it
    [InlineData("?venue=πλατεια")] // and so is venue
    [InlineData("?year=2025", "2025-07-23", "2025-01-04")]
    [InlineData("?minRating=5", "2026-05-23", "2025-07-23")]
    [InlineData("?venue=πλατεια νερου&artist=haken", "2025-07-23")] // filters combine
    public async Task AC14_Filter_details(string query, params string[] expectedDates)
    {
        using var client = CreateClient();
        await SeedAsync(client);

        await AssertDatesAsync(client, query, expectedDates);
    }

    /// A filter decides which concerts are returned, not which artists are shown in them.
    [Fact]
    public async Task AC14_Filtering_by_artist_still_returns_the_whole_lineup()
    {
        using var client = CreateClient();
        await SeedAsync(client);

        var page = await GetObjectAsync(client, "/v1/concerts?artist=haken");

        var concert = Assert.Single(page["items"]!.AsArray())!;
        Assert.Equal(["Dream Theater", "Haken"], Names(concert["artists"]!));
    }

    /// Rule 3.3.15: date descending, then title; total counts every match, not only this page.
    [Fact]
    public async Task AC14_List_is_paged_by_date_then_title()
    {
        using var client = CreateClient();
        await PostAsync(client, "Old", "2023-01-01", "Fuzz Club", 4, "Opeth");
        await PostAsync(client, "Same day B", "2024-01-01", "Fuzz Club", 4, "Opeth");
        await PostAsync(client, "Same day A", "2024-01-01", "Gagarin 205", 4, "Opeth");
        await PostAsync(client, "New", "2025-01-01", "Fuzz Club", 4, "Opeth");
        await PostAsync(client, "Not a match", "2026-01-01", "Fuzz Club", 4, "Haken");

        var first = await GetObjectAsync(client, "/v1/concerts?artist=opeth&pageSize=3");
        var second = await GetObjectAsync(client, "/v1/concerts?artist=opeth&pageSize=3&page=2");

        Assert.Equal(["New", "Same day A", "Same day B"], Titles(first));
        Assert.Equal(["Old"], Titles(second));
        Assert.Equal(4, Number(first, "total"));
        Assert.Equal(4, Number(second, "total"));
    }

    [Fact]
    public async Task AC15_A_page_of_20_concerts_takes_at_most_3_sql_commands()
    {
        using var client = CreateClient();
        for (var i = 1; i <= 20; i++)
        {
            await PostAsync(client, $"Concert {i}", $"2025-01-{i:00}", $"Venue {i}", 4, $"Artist {i}a", $"Artist {i}b", $"Artist {i}c");
        }
        Factory.Sql.Clear();

        var page = await GetObjectAsync(client, "/v1/concerts?pageSize=20");

        var commands = Factory.Sql.Commands;
        Assert.True(commands.Count is >= 1 and <= 3, $"Expected 1 to 3 SQL commands, got {commands.Count}:\n{string.Join("\n---\n", commands)}");
        var concerts = page["items"]!.AsArray();
        Assert.Equal(20, concerts.Count);
        Assert.Equal(60, concerts.Sum(c => c!["artists"]!.AsArray().Count));
    }

    // ---------- GET /v1/venues -----------

    [Fact]
    public async Task AC16_Venues_with_most_concerts_come_first()
    {
        using var client = CreateClient();
        await SeedAsync(client);

        var none = await GetObjectAsync(client, "/v1/venues?search=oaka");
        var all = await GetObjectAsync(client, "/v1/venues");

        Assert.Empty(none["items"]!.AsArray());
        Assert.Equal(0, Number(none, "total"));
        Assert.Equal(
            ["Πλατεία Νερού concerts=2", "Κύτταρο concerts=1", "ΟΑΚΑ concerts=1"],
            all["items"]!.AsArray().Select(a => $"{Text(a!, "name")} concerts={Number(a!, "concertCount")}"));
    }

    // ---------- GET /v1/artists ----------
    [Fact]
    public async Task AC17_Artists_have_their_concert_count_and_are_ordered_by_name_when_it_is_equal()
    {
        using var client = CreateClient();
        await SeedAsync(client);

        var none = await GetObjectAsync(client, "/v1/artists?search=θ");
        var all = await GetObjectAsync(client, "/v1/artists");

        Assert.Empty(none["items"]!.AsArray());
        Assert.Equal(0, Number(none, "total"));
        Assert.Equal(
            ["Anthrax", "Blind Guardian", "Dream Theater", "Haken", "Iron Maiden", "Megadeth", "Rock n Roll Children"],
            Names(all["items"]!));
        Assert.All(all["items"]!.AsArray(), a => Assert.Equal(1, Number(a!, "concertCount")));
        Assert.Equal(7, Number(all, "total"));
    }

    /// Rule 3.3.17: most concerts first, and the two counts don't affect each other.
    [Fact]
    public async Task AC17_Artists_with_most_concerts_come_first()
    {
        using var client = CreateClient();
        await PostAsync(client, "One", "2025-01-01", "Fuzz Club", 4, "Anthrax", "Opeth");
        await PostAsync(client, "Two", "2025-01-02", "Fuzz Club", 4, "Opeth", "Haken");
        await PostMediaAsync(client, "vinyl", "Opeth", "Ghost Reveries");
        await PostMediaAsync(client, "cd", "Opeth", "Damnation");
        await PostMediaAsync(client, "cd", "Opeth", "Watershed");
        await PostMediaAsync(client, "cd", "Gojira", "Magma");

        var artists = await GetObjectAsync(client, "/v1/artists");

        Assert.Equal(
            ["Opeth concerts=2 media=3", "Anthrax concerts=1 media=0", "Haken concerts=1 media=0", "Gojira concerts=0 media=1"],
            artists["items"]!.AsArray().Select(a => $"{Text(a!, "name")} concerts={Number(a!, "concertCount")} media={Number(a!, "mediaCount")}"));
    }

    [Fact]
    public async Task AC17_Artist_search_finds_part_of_the_normalised_name()
    {
        using var client = CreateClient();
        await SeedAsync(client);

        var found = await GetObjectAsync(client, "/v1/artists?search=MÁID");

        Assert.Equal(["Iron Maiden"], Names(found["items"]!));
        Assert.Equal(1, Number(found, "total"));
    }

    /// Rule 3.3.17: pages are cut from the sorted list, so page 1 has the most concerts.
    /// Alpha is first by name and by creation, but has the fewest concerts: neither order may decide the pages.
    [Theory]
    [InlineData("artists")]
    [InlineData("venues")]
    public async Task Summaries_are_sorted_before_they_are_paged(string list)
    {
        using var client = CreateClient();
        await PostAsync(client, "One", "2025-01-01", "Alpha", 4, "Alpha");
        await PostAsync(client, "Two", "2025-01-02", "Beta", 4, "Beta");
        await PostAsync(client, "Three", "2025-01-03", "Beta", 4, "Beta");
        await PostAsync(client, "Four", "2025-01-04", "Gamma", 4, "Gamma");
        await PostAsync(client, "Five", "2025-01-05", "Gamma", 4, "Gamma");
        await PostAsync(client, "Six", "2025-01-06", "Gamma", 4, "Gamma");

        var first = await GetObjectAsync(client, $"/v1/{list}?pageSize=2");
        var second = await GetObjectAsync(client, $"/v1/{list}?pageSize=2&page=2");

        Assert.Equal(["Gamma", "Beta"], Names(first["items"]!));
        Assert.Equal(["Alpha"], Names(second["items"]!));
        Assert.Equal(3, Number(first, "total"));
    }

    // ---------- Must warn ----------

    [Fact]
    public async Task W01_Artist_spelled_differently_is_logged_once()
    {
        using var client = CreateClient();
        await PostAsync(client, "Crush the World Tour", "2024-06-14", "Πλατεία Νερού", 4, "Megadeth", "Blind Guardian", "Grand Magus");
        Factory.Logs.Clear();

        await PostAsync(client, "Second night", "2025-07-23", "ΠΛΑΤΕΙΑ ΝΕΡΟΥ", 4, "megadeth", "Sepultura");

        var warning = Assert.Single(Warnings("matched existing artist"));
        Assert.Equal("Artist 'megadeth' matched existing artist 'Megadeth'.", warning.Message);
        Assert.Contains(new KeyValuePair<string, string?>("Requested", "megadeth"), warning.StructuredState!);
        Assert.Contains(new KeyValuePair<string, string?>("Existing", "Megadeth"), warning.StructuredState!);
    }

    [Fact]
    public async Task W02_Venue_spelled_differently_is_logged_once_and_the_same_spelling_is_not()
    {
        using var client = CreateClient();
        await PostAsync(client, "Crush the World Tour", "2024-06-14", "Πλατεία Νερού", 4, "Megadeth");
        Factory.Logs.Clear();

        await PostAsync(client, "Second night", "2025-07-23", "ΠΛΑΤΕΙΑ ΝΕΡΟΥ", 4, "Megadeth");

        var warning = Assert.Single(Warnings("matched existing venue"));
        Assert.Equal("Venue 'ΠΛΑΤΕΙΑ ΝΕΡΟΥ' matched existing venue 'Πλατεία Νερού'.", warning.Message);
        Assert.Contains(new KeyValuePair<string, string?>("Requested", "ΠΛΑΤΕΙΑ ΝΕΡΟΥ"), warning.StructuredState!);
        Assert.Contains(new KeyValuePair<string, string?>("Existing", "Πλατεία Νερού"), warning.StructuredState!);

        Factory.Logs.Clear();
        await PostAsync(client, "Third night", "2025-07-24", "Πλατεία Νερού", 4, "Megadeth");
        Assert.Empty(Warnings("matched existing"));
    }

    // ---------- Safe logging (rule 3.3.18) ----------

    /// A line break in a title would let a user write fake lines into the log.
    [Fact]
    public async Task LogSafe_Line_breaks_in_a_media_title_become_spaces_in_the_log()
    {
        using var client = CreateClient();
        Factory.Logs.Clear();

        await PostMediaAsync(client, "cd", "Pink Floyd", "Wish You\r\nWere Here", releaseYear: 1975);

        var warning = Assert.Single(Warnings("has release year"));
        Assert.Equal(
            "Cd 'Wish You  Were Here' has release year 1975, before the format existed (1982); saved anyway, check the year.",
            warning.Message);
    }

    [Fact]
    public async Task LogSafe_Line_breaks_in_artist_and_venue_names_become_spaces_in_the_log()
    {
        using var client = CreateClient();
        await PostAsync(client, "One", "2025-01-01", "Fuzz Club", 4, "Blind Guardian");
        Factory.Logs.Clear();

        await PostAsync(client, "Two", "2025-01-02", "fuzz\nclub", 4, "blind\r\nguardian");

        Assert.Equal(
            "Artist 'blind  guardian' matched existing artist 'Blind Guardian'.",
            Assert.Single(Warnings("matched existing artist")).Message);
        Assert.Equal(
            "Venue 'fuzz club' matched existing venue 'Fuzz Club'.",
            Assert.Single(Warnings("matched existing venue")).Message);
    }

    /// The stored name was typed by a user too, so it can hold the line break instead of the request.
    [Fact]
    public async Task LogSafe_Line_breaks_in_stored_names_become_spaces_in_the_log()
    {
        using var client = CreateClient();
        await PostAsync(client, "One", "2025-01-01", "Fuzz\nClub", 4, "Blind\r\nGuardian");
        Factory.Logs.Clear();

        await PostAsync(client, "Two", "2025-01-02", "fuzz club", 4, "blind guardian");

        Assert.Equal(
            "Artist 'blind guardian' matched existing artist 'Blind  Guardian'.",
            Assert.Single(Warnings("matched existing artist")).Message);
        Assert.Equal(
            "Venue 'fuzz club' matched existing venue 'Fuzz Club'.",
            Assert.Single(Warnings("matched existing venue")).Message);
    }

    // ---------- Helpers ----------

    /// The AC-14 concerts for the given client (alice), plus one of bob's that must never show up in alice's results.
    private async Task SeedAsync(HttpClient client)
    {
        await PostAsync(client, "Crush the World Tour", "2024-06-14", "Πλατεία Νερού", 4, "Megadeth", "Blind Guardian");
        await PostAsync(client, "Dio tribute", "2025-01-04", "Κύτταρο", 4, "Rock n Roll Children");
        await PostAsync(client, "Prog night", "2025-07-23", "Πλατεία Νερού", 5, "Dream Theater", "Haken");
        await PostAsync(client, "Iron night", "2026-05-23", "ΟΑΚΑ", 5, "Iron Maiden", "Anthrax");

        using var bob = CreateClient("bob");
        await PostAsync(bob, "Bob's iron night", "2025-07-24", "Πλατεία Νερού", 5, "Megadeth", "Iron Maiden", "Haken");
    }

    private static async Task AssertDatesAsync(HttpClient client, string query, string[] expectedDates)
    {
        var page = await GetObjectAsync(client, $"/v1/concerts{query}");

        Assert.Equal(expectedDates, page["items"]!.AsArray().Select(c => Text(c!, "date")));
        Assert.Equal(expectedDates.Length, Number(page, "total"));
    }

    private static async Task PostAsync(
        HttpClient client, string title, string date, string venue, int rating, params string[] artists)
    {
        var response = await client.PostAsJsonAsync("/v1/concerts", new { title, date, venue, rating, artists }, Ct);
        Assert.True(
            response.StatusCode == HttpStatusCode.Created,
            $"Setup POST failed with {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
    }

    private static async Task PostMediaAsync(
        HttpClient client, string format, string artist, string title, int? releaseYear = null)
    {
        var response = await client.PostAsJsonAsync("/v1/media", new { format, title, artist, releaseYear }, Ct);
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

    private FakeLogRecord[] Warnings(string containing) =>
        [.. Factory.Logs.GetSnapshot().Where(r => r.Level == LogLevel.Warning && r.Message.Contains(containing, StringComparison.Ordinal))];

    private static string[] Names(JsonNode items) => [.. items.AsArray().Select(i => Text(i!, "name"))];

    private static string[] Titles(JsonObject page) => [.. page["items"]!.AsArray().Select(c => Text(c!, "title"))];

    private static int Number(JsonNode node, string property) =>
        node[property]?.GetValue<int>()
        ?? throw new Xunit.Sdk.XunitException($"Expected a '{property}' number in: {node.ToJsonString()}");

    private static string Text(JsonNode node, string property) =>
        node[property]?.GetValue<string>()
        ?? throw new Xunit.Sdk.XunitException($"Expected a '{property}' value in: {node.ToJsonString()}");
}
