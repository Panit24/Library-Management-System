using Library.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Library.Infrastructure.Persistence;

/// <summary>
/// Single place that configures the DbContext, shared by the runtime DI registration (Phase 3),
/// the design-time factory used by "dotnet ef", and the integration tests (Phase 10).
/// </summary>
public static class LibraryDbContextOptions
{
    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        return builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(new AuditableEntityInterceptor(timeProvider))
            .ConfigureWarnings(warnings => warnings.Ignore(
                // Loans keep pointing at soft-deleted books/copies on purpose (history). History queries
                // use IgnoreQueryFilters(), so this "required navigation + query filter" warning is expected.
                CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning));
    }
}
