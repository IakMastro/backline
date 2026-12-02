using System.Net.Http.Headers;

namespace Backline.Api.Tests.Infrastructure;

/// <summary>
/// Base for every test class: empty database, fresh app host, fake clock at 2026-11-30T10:00:00Z.
/// </summary>
public abstract class ApiTestBase(PostgresFixture postgres) : IAsyncLifetime
{
    protected PostgresFixture Postgres { get; } = postgres;

    private BacklineApiFactory? _factory;

    protected BacklineApiFactory Factory =>
        _factory ?? throw new InvalidOperationException("Factory is created in InitializeAsync.");

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    public virtual async ValueTask InitializeAsync()
    {
        await Postgres.ResetAsync(Ct);
        _factory = new BacklineApiFactory(Postgres.ConnectionString);
    }

    public virtual async ValueTask DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
        GC.SuppressFinalize(this);
    }

    /// <summary>A client carrying a valid token for <paramref name="sub"/>; pass null for no token.</summary>
    protected HttpClient CreateClient(string? sub = "alice")
    {
        var client = Factory.CreateClient();
        if (sub is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(sub));
        }
        return client;
    }

    /// <summary>The exception and everything nested in it (inner and aggregate), outermost first.</summary>
    protected static IEnumerable<Exception> Chain(Exception? exception)
    {
        if (exception is null)
        {
            yield break;
        }
        yield return exception;
        var inners = exception is AggregateException aggregate
            ? aggregate.InnerExceptions
            : (IEnumerable<Exception>)[exception.InnerException!];
        foreach (var inner in inners.Where(e => e is not null))
        {
            foreach (var nested in Chain(inner))
            {
                yield return nested;
            }
        }
    }
}
