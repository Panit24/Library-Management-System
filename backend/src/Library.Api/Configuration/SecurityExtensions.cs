using System.Globalization;
using System.Security.Cryptography;
using System.Threading.RateLimiting;
using Library.Api.Auth;
using Library.Application.Common.Interfaces;
using Library.Application.Identity;
using Library.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Library.Api.Configuration;

public static class SecurityExtensions
{
    public const string AuthRateLimitPolicy = "auth";

    // Generated once per process: lets "dotnet run" work in Development without committing a key.
    // Tokens become invalid when the API restarts - acceptable for local development only.
    private static readonly string DevelopmentSigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    public static IServiceCollection AddSecurity(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        if (environment.IsDevelopment())
        {
            services.PostConfigure<JwtOptions>(o =>
            {
                if (string.IsNullOrWhiteSpace(o.SigningKey))
                {
                    o.SigningKey = DevelopmentSigningKey;
                }
            });
        }

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        // Configured lazily from the validated JwtOptions (so test/env overrides always apply).
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false; // keep "sub"/"role" claim names exactly as issued
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = JwtTokenService.CreateSigningKey(jwt.SigningKey),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                    NameClaimType = JwtTokenService.NameClaim,
                    RoleClaimType = JwtTokenService.RoleClaim,
                };

                // A valid signature isn't enough: the account may have been deactivated or its role changed after the
                // token was issued. One primary-key lookup per request makes such changes effective immediately.
                bearer.Events = new JwtBearerEvents { OnTokenValidated = EnsureAccountStillValidAsync };
            });

        services.AddAuthorization(Policies.Configure);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();

        // Brute-force protection for login/register: N attempts per client IP per minute.
        var permitLimit = configuration.GetValue("RateLimiting:AuthPermitLimit", 10);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AuthRateLimitPolicy, httpContext => RateLimitPartition.GetFixedWindowLimiter(
                httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });

        return services;
    }

    private static async Task EnsureAccountStillValidAsync(TokenValidatedContext context)
    {
        var principal = context.Principal;
        var subject = principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (!long.TryParse(subject, NumberStyles.Integer, CultureInfo.InvariantCulture, out var userId))
        {
            context.Fail("Token has no valid subject.");
            return;
        }

        var users = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
        var user = await users.GetDtoByIdAsync(userId, context.HttpContext.RequestAborted);
        var tokenRole = principal!.FindFirst(JwtTokenService.RoleClaim)?.Value;
        if (user is null || !user.IsActive || user.Role != tokenRole)
        {
            context.Fail("The account is inactive or its role has changed. Please sign in again.");
        }
    }
}
