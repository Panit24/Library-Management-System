using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Library.Infrastructure.Persistence;

/// <summary>
/// Deployment step, run by the one-shot "migrator" container BEFORE the API starts (never by the API itself,
/// so several API replicas can't race to migrate). Applies pending EF Core migrations and, optionally,
/// the idempotent demo seed script.
/// </summary>
public static partial class DatabaseInitializer
{
    public static async Task RunAsync(IServiceProvider services, bool seed, string seedScriptPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));

        var pending = (await context.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        LogMigrating(logger, pending.Count, string.Join(", ", pending));
        await context.Database.MigrateAsync(cancellationToken);

        if (!seed)
        {
            LogSeedSkipped(logger);
            return;
        }

        if (!File.Exists(seedScriptPath))
        {
            throw new FileNotFoundException("Seed script not found.", seedScriptPath);
        }

        // Plain ADO.NET: the script is multi-statement SQL with its own BEGIN/COMMIT. EF's raw-SQL helpers would
        // treat any '{' as a format placeholder, so the file is executed verbatim instead.
        // A dedicated connection: never depend on whatever state EF left its own connection in after migrating.
        await using var connection = new NpgsqlConnection(context.Database.GetConnectionString());
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(await File.ReadAllTextAsync(seedScriptPath, cancellationToken), connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
        LogSeeded(logger, seedScriptPath);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying {Count} pending migration(s): {Migrations}")]
    private static partial void LogMigrating(ILogger logger, int count, string migrations);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo seed disabled (Database:Seed=false)")]
    private static partial void LogSeedSkipped(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Seed script {Path} applied (idempotent)")]
    private static partial void LogSeeded(ILogger logger, string path);
}
