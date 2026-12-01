using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Library.IntegrationTests.Infrastructure;

/// <summary>
/// Boots the real API in memory (same Program.cs, same pipeline) pointed at the test database.
/// Configuration is injected with UseSetting, exactly like environment variables in production.
/// </summary>
public sealed class LibraryApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    public const string TestJwtSigningKey = "integration-tests-signing-key-at-least-32-bytes-long!";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:LibraryDb", connectionString);
        builder.UseSetting("Swagger:Enabled", "true");
        builder.UseSetting("Jwt:SigningKey", TestJwtSigningKey);
        builder.UseSetting("RateLimiting:AuthPermitLimit", "10000");
        builder.UseSetting("PasswordHashing:WorkFactor", "4"); // fast hashing in tests (production: 12)
        builder.UseSetting("LoanPolicy:MaxActiveLoansPerUser", "3");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
        builder.UseSetting("Serilog:WriteTo:File:Args:path", Path.Combine(Path.GetTempPath(), "library-api-tests", "log-.json"));

        // Test-only controllers (e.g. endpoints that throw) live in this assembly.
        builder.ConfigureTestServices(services =>
            services.AddControllers().AddApplicationPart(typeof(LibraryApiFactory).Assembly));
    }
}
