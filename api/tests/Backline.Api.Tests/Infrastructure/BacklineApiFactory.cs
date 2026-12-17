using Backline.Api.Infrastructure.Database;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Backline.Api.Tests.Infrastructure;

/// <summary>
/// Runs the real Program in memory against the test Postgres container.
/// One factory per test, so each test gets a fresh clock and a fresh log collector.
/// </summary>
public sealed class BacklineApiFactory(string connectionString, string environment = "Development")
    : WebApplicationFactory<Program>
{
    public static readonly DateTimeOffset StartTime = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    /// <summary>The app's TimeProvider. Advance it with Clock.SetUtcNow(...) or Clock.Advance(...).</summary>
    public FakeTimeProvider Clock { get; } = new(StartTime);

    /// <summary>Every log record the app wrote (W-01, W-02).</summary>
    public FakeLogCollector Logs => Services.GetRequiredService<FakeLogCollector>();

    /// <summary>Every SQL query the app ran (EX-04 AC-15).</summary>
    public CommandCounter Sql { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);

        // UseSetting values are visible to code in Program.cs that runs before builder.Build().
        builder.UseSetting("ConnectionStrings:Backline", connectionString);
        builder.UseSetting("Backline:Database:MigrateOnStartup", "false");

        builder.ConfigureLogging(logging => logging.AddFakeLogging());

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.ConfigureDbContext<BacklineDbContext>(options => options.AddInterceptors(Sql));

            // Has no effect until Part D registers JWT bearer; then it swaps the dev-token
            // settings for the test issuer, audience and signing key.
            services.PostConfigure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme,
                options => options.TokenValidationParameters = TestTokens.ValidationParameters());
        });
    }
}
