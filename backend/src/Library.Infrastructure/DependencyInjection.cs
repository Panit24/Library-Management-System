using Library.Application.Catalog;
using Library.Application.Circulation;
using Library.Application.Common.Interfaces;
using Library.Application.Identity;
using Library.Infrastructure.Identity;
using Library.Infrastructure.Persistence;
using Library.Infrastructure.Persistence.Repositories;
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

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IBookRepository, BookRepository>();
        services.AddScoped<ILoanRepository, LoanRepository>();
        services.AddScoped<IDashboardQueries, DashboardQueries>();
        services.AddScoped(typeof(ILookupRepository<>), typeof(LookupRepository<>)); // open generic: one registration, four entities

        // ---- Security -------------------------------------------------------------------------------------
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .Validate(o => System.Text.Encoding.UTF8.GetByteCount(o.SigningKey) >= 32,
                "Jwt:SigningKey must be configured and at least 32 bytes long (use user-secrets or an environment variable).")
            .Validate(o => !o.SigningKey.Contains("change-me", StringComparison.OrdinalIgnoreCase),
                "Jwt:SigningKey still contains the placeholder from .env.example. Generate a real secret, e.g. `openssl rand -base64 48`.")
            .Validate(o => o.ExpiryMinutes is > 0 and <= 1440, "Jwt:ExpiryMinutes must be between 1 and 1440.")
            .ValidateOnStart();
        services.AddOptions<PasswordHashingOptions>()
            .BindConfiguration(PasswordHashingOptions.SectionName)
            .Validate(o => o.WorkFactor is >= 4 and <= 16, "PasswordHashing:WorkFactor must be between 4 and 16.")
            .ValidateOnStart();
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        // Readiness: "can this instance serve traffic?" → requires the database.
        services.AddHealthChecks()
            .AddDbContextCheck<LibraryDbContext>(name: "database", tags: [ReadinessTag]);

        return services;
    }
}
