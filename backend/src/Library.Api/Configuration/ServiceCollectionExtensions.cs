using System.Diagnostics;
using System.Reflection;
using System.Text.Json.Serialization;
using Library.Api.Errors;
using Library.Api.Middleware;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.OpenApi.Models;

namespace Library.Api.Configuration;

/// <summary>Registers the Presentation layer's services (HTTP concerns only).</summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPresentation(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers()
            .AddJsonOptions(options =>
            {
                // Enums travel as readable strings ("OnLoan"), not numbers.
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            });

        // RFC 7807 ProblemDetails for every error response, enriched with ids for log correlation.
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var http = context.HttpContext;
            context.ProblemDetails.Instance ??= $"{http.Request.Method} {http.Request.Path}";
            context.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? http.TraceIdentifier;
            if (http.Items.TryGetValue(CorrelationIdMiddleware.ItemKey, out var correlationId))
            {
                context.ProblemDetails.Extensions["correlationId"] = correlationId;
            }
        });
        services.AddExceptionHandler<GlobalExceptionHandler>();

        var cors = configuration.GetSection(CorsOptions.SectionName).Get<CorsOptions>() ?? new CorsOptions();
        services.AddCors(options => options.AddPolicy(CorsOptions.PolicyName, policy => policy
            .WithOrigins(cors.AllowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders(CorrelationIdMiddleware.HeaderName)));

        // Behind a reverse proxy (nginx in Docker) every request comes FROM the proxy. Trusting X-Forwarded-For
        // restores the real client IP, otherwise the per-IP login rate limit would throttle all users together.
        // Only enable where the API is reachable exclusively through the proxy network.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            if (configuration.GetValue<bool>("ReverseProxy:TrustForwardedHeaders"))
            {
                // Trust the header only from private (Docker-network) addresses where the proxy lives, never from
                // arbitrary clients. docker-compose additionally publishes the API port on 127.0.0.1 only, so
                // nobody on the network can reach the API directly and forge X-Forwarded-For.
                options.KnownProxies.Clear();
                options.KnownNetworks.Clear();
                var networks = configuration.GetSection("ReverseProxy:KnownNetworks").Get<string[]>()
                    ?? ["10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16"];
                foreach (var network in networks)
                {
                    var parts = network.Split('/');
                    options.KnownNetworks.Add(new IPNetwork(System.Net.IPAddress.Parse(parts[0]), int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture)));
                }
            }
        });

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Library Management System API",
                Version = "v1",
                Description = "Three-tier ASP.NET Core 8 Web API for the Library Management System.",
            });

            // "Authorize" button in Swagger UI: paste the accessToken from POST /api/v1/auth/login.
            var bearer = new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "JWT access token from /api/v1/auth/login",
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
            };
            options.AddSecurityDefinition("Bearer", bearer);
            options.AddSecurityRequirement(new OpenApiSecurityRequirement { [bearer] = [] });

            var xmlFile = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
            if (File.Exists(xmlFile))
            {
                options.IncludeXmlComments(xmlFile);
            }
        });

        return services;
    }
}
