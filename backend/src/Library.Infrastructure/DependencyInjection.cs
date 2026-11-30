using Library.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Library.Infrastructure;

/// <summary>Registers everything the Data Access layer owns.</summary>
public static class DependencyInjection
{
    public const string ReadinessTag = "ready";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // .NET 8's abstraction over "now"; tests can replace it with a fake clock.
        services.TryAddSingleton(TimeProvider.System);

        services.AddOptions<DatabaseOptions>()
            .Configure<IConfiguration>((options, configuration) =>
                options.ConnectionString = configuration.GetConnectionString(DatabaseOptions.ConnectionStringName) ?? string.Empty)
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.ConnectionString),
                $"ConnectionStrings:{DatabaseOptions.ConnectionStringName} is not configured.")
            .ValidateOnStart();

        // Scoped (one DbContext per HTTP request) is the EF Core default and the right lifetime for a unit of work.
        services.AddDbContext<LibraryDbContext>((serviceProvider, builder) =>
            LibraryDbContextOptions.Configure(
                builder,
                serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString,
                serviceProvider.GetRequiredService<TimeProvider>()));

        // Readiness: "can this instance serve traffic?" → requires the database.
        services.AddHealthChecks()
            .AddDbContextCheck<LibraryDbContext>(name: "database", tags: [ReadinessTag]);

        return services;
    }
}
