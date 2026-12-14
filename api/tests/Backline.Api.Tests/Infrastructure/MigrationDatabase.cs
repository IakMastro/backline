using Backline.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Backline.Api.Tests.Infrastructure;

/// <summary>
/// A throwaway database on the shared Postgres container, for tests that move the schema to a
/// <em>specific</em> migration, up or down (EX-04 AC-04..AC-06).
/// </summary>
/// <remarks>
/// The shared database from <see cref="PostgresFixture"/> is migrated to latest once and only ever
/// truncated. Migrating it down would change the schema under every other test, so each migration
/// test gets its own empty database instead, and drops it afterwards.
/// </remarks>
public sealed class MigrationDatabase : IAsyncDisposable
{
    private readonly string _serverConnectionString;
    private readonly BacklineApiFactory _factory;

    private MigrationDatabase(string serverConnectionString, string name)
    {
        _serverConnectionString = serverConnectionString;
        Name = name;
        ConnectionString = new NpgsqlConnectionStringBuilder(serverConnectionString) { Database = name }.ConnectionString;
        // The app's own DbContext registration, so migrations run with exactly the app's model (snake_case included).
        _factory = new BacklineApiFactory(ConnectionString);
    }

    public string Name { get; }

    public string ConnectionString { get; }

    /// <summary>Creates an empty database with no tables and no migration history.</summary>
    public static async Task<MigrationDatabase> CreateAsync(PostgresFixture postgres, CancellationToken cancellationToken)
    {
        var name = $"backline_migration_{Guid.NewGuid():N}";
        await Sql.ExecuteAsync(postgres.ConnectionString, $"""CREATE DATABASE "{name}" """, cancellationToken);
        return new MigrationDatabase(postgres.ConnectionString, name);
    }

    /// <summary>
    /// Moves the schema to <paramref name="migration"/>, a migration name such as <c>"InitialMedia"</c>
    /// (or its full id). Applies pending migrations up to it, or reverts later ones with their <c>Down</c>.
    /// Unlike <c>Database.MigrateAsync()</c>, which always goes to the latest migration.
    /// </summary>
    public async Task MigrateToAsync(string migration, CancellationToken cancellationToken)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BacklineDbContext>();
        var migrator = db.GetInfrastructure().GetRequiredService<IMigrator>();
        await migrator.MigrateAsync(migration, cancellationToken);
    }

    public Task ExecuteAsync(string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters) =>
        Sql.ExecuteAsync(ConnectionString, sql, cancellationToken, parameters);

    public Task<T> ScalarAsync<T>(string sql, CancellationToken cancellationToken) =>
        Sql.ScalarAsync<T>(ConnectionString, sql, cancellationToken);

    public Task<List<string>> ColumnAsync(string sql, CancellationToken cancellationToken) =>
        Sql.ColumnAsync(ConnectionString, sql, cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        await using (var connection = new NpgsqlConnection(ConnectionString))
        {
            NpgsqlConnection.ClearPool(connection);
        }
        // WITH (FORCE) ends any connection still open on it (Postgres 13+).
        await Sql.ExecuteAsync(_serverConnectionString, $"""DROP DATABASE IF EXISTS "{Name}" WITH (FORCE)""", CancellationToken.None);
    }
}
