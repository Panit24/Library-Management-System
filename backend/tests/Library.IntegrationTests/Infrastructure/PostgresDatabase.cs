using Library.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Library.IntegrationTests.Infrastructure;

/// <summary>
/// Provides a REAL, empty, fully migrated PostgreSQL database for the test run.
/// <list type="bullet">
/// <item>Default: starts a throw-away <c>postgres:17-alpine</c> container with Testcontainers (needs Docker).</item>
/// <item>If <c>TEST_DB_CONNECTION</c> is set: creates a uniquely named database on that server and drops it
/// afterwards (used by the Docker Compose "test" profile and when Docker isn't available locally).</item>
/// </list>
/// </summary>
public sealed class PostgresDatabase : IAsyncLifetime
{
    public const string ExternalServerVariable = "TEST_DB_CONNECTION";

    private PostgreSqlContainer? _container;
    private string? _serverConnectionString;
    private string? _databaseName;

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        var external = Environment.GetEnvironmentVariable(ExternalServerVariable);
        if (!string.IsNullOrWhiteSpace(external))
        {
            _serverConnectionString = external;
            _databaseName = $"library_test_{Guid.NewGuid():N}";
            await ExecuteOnServerAsync($"CREATE DATABASE \"{_databaseName}\"");
            ConnectionString = new NpgsqlConnectionStringBuilder(external) { Database = _databaseName }.ConnectionString;
        }
        else
        {
            _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
            await _container.StartAsync();
            ConnectionString = _container.GetConnectionString();
        }

        await using var context = CreateDbContext();
        await context.Database.MigrateAsync();
    }

    public LibraryDbContext CreateDbContext()
    {
        var builder = new DbContextOptionsBuilder<LibraryDbContext>();
        LibraryDbContextOptions.Configure(builder, ConnectionString, TimeProvider.System);
        return new LibraryDbContext(builder.Options);
    }

    public async Task DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
            return;
        }

        if (_databaseName is not null)
        {
            NpgsqlConnection.ClearAllPools();
            await ExecuteOnServerAsync($"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)");
        }
    }

    private async Task ExecuteOnServerAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_serverConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
