using Backline.Api.Infrastructure.Database;
using Backline.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(PostgresFixture))]

namespace Backline.Api.Tests.Infrastructure;

/// <summary>
/// One real Postgres container for the whole test run (D-13, A-13).
/// Migrations are applied once here; each test then starts from empty tables via <see cref="ResetAsync"/>.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string ConnectionString => _container.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();

        // Apply migrations through the app's own DbContext registration, so the model the
        // migrations are checked against is exactly the one the app uses (snake_case included).
        // Until Program.cs registers BacklineDbContext there is nothing to migrate, so skip.
        await using var factory = new BacklineApiFactory(ConnectionString);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetService<BacklineDbContext>();
        if (db is not null)
        {
            await db.Database.MigrateAsync();
        }
    }

    /// <summary>Empties every table except the migrations history.</summary>
    public async Task ResetAsync(CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            """
            DO $$
            DECLARE t record;
            BEGIN
              FOR t IN SELECT tablename FROM pg_tables
                       WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory'
              LOOP
                EXECUTE format('TRUNCATE TABLE %I CASCADE', t.tablename);
              END LOOP;
            END $$;
            """,
            connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Runs a query that returns one value, e.g. <c>SELECT count(*) FROM media_items</c> (a long).</summary>
    public async Task<T> ScalarAsync<T>(string sql, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <summary>Runs a query and returns its first column as strings, one per row.</summary>
    public async Task<List<string>> ColumnAsync(string sql, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var values = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            values.Add(reader.GetString(0));
        }
        return values;
    }

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();
}
