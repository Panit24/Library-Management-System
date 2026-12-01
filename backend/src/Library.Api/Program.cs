using Library.Api.Configuration;
using Library.Api.Middleware;
using Library.Application;
using Library.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Serilog;

// A minimal logger for problems that happen before configuration is loaded (e.g. invalid appsettings).
Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // ---- Logging: Serilog, configured from appsettings ("Serilog" section) -----------------------------
    builder.Services.AddSerilog((services, logger) => logger
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    // ---- Composition root: each tier registers its own services -----------------------------------------
    builder.Services
        .AddPresentation(builder.Configuration)  // Presentation: controllers, ProblemDetails, Swagger, CORS
        .AddSecurity(builder.Configuration, builder.Environment) // JWT authentication, RBAC policies, rate limiting
        .AddApplication()                        // Business: use cases, validators
        .AddInfrastructure();                    // Data access: EF Core / PostgreSQL, health checks

    var app = builder.Build();

    // "dotnet Library.Api.dll --migrate": run as the one-shot migrator (Docker), then exit.
    if (args.Contains("--migrate", StringComparer.Ordinal))
    {
        await Library.Infrastructure.Persistence.DatabaseInitializer.RunAsync(
            app.Services,
            seed: app.Configuration.GetValue<bool>("Database:Seed"),
            seedScriptPath: app.Configuration["Database:SeedScriptPath"] ?? Path.Combine(AppContext.BaseDirectory, "database", "seed.sql"));
        return;
    }

    // ---- HTTP pipeline (order matters: each middleware wraps everything after it) ------------------------
    app.UseForwardedHeaders();                       // 0. behind nginx: real client IP/scheme (rate limiting, logs)
    app.UseMiddleware<CorrelationIdMiddleware>();   // 1. id first, so every later log line carries it
    app.UseSerilogRequestLogging();                  // 2. one structured log line per request (method, path, status, ms)
    app.UseExceptionHandler();                       // 3. exceptions -> ProblemDetails (GlobalExceptionHandler)
    app.UseStatusCodePages();                        // 4. empty 404/405... responses -> ProblemDetails too

    if (app.Configuration.GetValue<bool>("Swagger:Enabled"))
    {
        app.UseSwagger();
        app.UseSwaggerUI(options => options.DocumentTitle = "Library API");
    }

    app.UseCors(CorsOptions.PolicyName);
    app.UseRateLimiter();
    app.UseAuthentication();                         // who are you? (validates the Bearer token)
    app.UseAuthorization();                          // are you allowed? (policies / fallback policy)

    app.MapControllers();

    // Liveness: the process is up (no dependencies checked). Readiness: it can serve traffic (database reachable).
    app.MapHealthChecks("/health/live", new HealthCheckOptions
    {
        Predicate = _ => false,
        ResponseWriter = HealthCheckResponseWriter.WriteAsync,
    }).AllowAnonymous();
    app.MapHealthChecks("/health/ready", new HealthCheckOptions
    {
        Predicate = check => check.Tags.Contains(Library.Infrastructure.DependencyInjection.ReadinessTag),
        ResponseWriter = HealthCheckResponseWriter.WriteAsync,
    }).AllowAnonymous();

    await app.RunAsync();
}
catch (Exception exception) when (exception is not HostAbortedException)
{
    // HostAbortedException is thrown intentionally by "dotnet ef" tooling; anything else is a real startup failure.
    Log.Fatal(exception, "The Library API failed to start");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

/// <summary>Exposed so integration tests can boot the API with WebApplicationFactory&lt;Program&gt;.</summary>
public partial class Program;
