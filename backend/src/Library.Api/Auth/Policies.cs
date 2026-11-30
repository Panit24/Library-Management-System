using Library.Domain.Identity;
using Microsoft.AspNetCore.Authorization;

namespace Library.Api.Auth;

/// <summary>
/// Role-based authorization policies. Controllers reference POLICIES (capabilities), not raw role names,
/// so changing who may do what is a one-line change here.
/// </summary>
public static class Policies
{
    /// <summary>Librarian / Administrator: inventory, circulation desk, full history.</summary>
    public const string RequireStaff = nameof(RequireStaff);

    /// <summary>Administrator only: user account management.</summary>
    public const string RequireAdmin = nameof(RequireAdmin);

    /// <summary>End users (members): self-service borrowing.</summary>
    public const string RequireMember = nameof(RequireMember);

    public static void Configure(AuthorizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.AddPolicy(RequireStaff, p => p.RequireAuthenticatedUser().RequireRole(RoleNames.Admin, RoleNames.Librarian));
        options.AddPolicy(RequireAdmin, p => p.RequireAuthenticatedUser().RequireRole(RoleNames.Admin));
        options.AddPolicy(RequireMember, p => p.RequireAuthenticatedUser().RequireRole(RoleNames.Member));

        // Secure by default: every endpoint requires a valid token unless it explicitly says [AllowAnonymous].
        options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    }
}
