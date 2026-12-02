using System.Net;
using System.Text.Json;
using Backline.Api.Infrastructure;
using Backline.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Backline.Api.Tests.HostSetup;

/// EX-02 Part A: host, configuration, health, errors (§6.1 AC-01..AC-03, §6.2 F-01, F-02).
public sealed class PartA_HostTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    [Fact]
    public async Task AC01_Health_returns_200_Healthy()
    {
        using var client = CreateClient(sub: null);

        var response = await client.GetAsync("/health", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public void AC02_Options_have_defaults()
    {
        var options = Factory.Services.GetRequiredService<IOptions<BacklineOptions>>().Value;

        Assert.Equal(20, options.Paging.DefaultPageSize);
        Assert.Equal(100, options.Paging.MaxPageSize);
        Assert.False(options.Database.MigrateOnStartup);
    }

    [Fact]
    public async Task AC03_Unknown_route_returns_404_problem_details()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/v1/nope", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal(404, body.RootElement.GetProperty("status").GetInt32());
    }

    [Theory]
    [InlineData("Backline:Paging:DefaultPageSize", "0", "DefaultPageSize")]
    [InlineData("Backline:Paging:MaxPageSize", "1000", "MaxPageSize")]
    public async Task F01_Invalid_paging_options_fail_startup(string key, string value, string failingProperty)
    {
        await using var factory = Factory.WithWebHostBuilder(b => b.UseSetting(key, value));

        var exception = Record.Exception(() => factory.Services);

        Assert.NotNull(exception);
        var validation = Chain(exception).OfType<OptionsValidationException>().FirstOrDefault();
        Assert.True(validation is not null, $"Expected an OptionsValidationException, got: {exception}");
        Assert.Contains(failingProperty, validation.Message);
    }

    [Fact]
    public async Task F02_Missing_connection_string_fails_startup()
    {
        await using var factory = Factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Backline", ""));

        var exception = Record.Exception(() => factory.Services);

        Assert.NotNull(exception);
        Assert.True(
            Chain(exception).Any(e => e is InvalidOperationException
                                      && e.Message == "Connection string 'Backline' is missing."),
            $"Expected InvalidOperationException \"Connection string 'Backline' is missing.\", got: {exception}");
    }
}
