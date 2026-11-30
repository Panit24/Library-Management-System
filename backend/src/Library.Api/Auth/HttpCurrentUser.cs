using System.Globalization;
using Library.Application.Common.Interfaces;
using Library.Domain.Identity;
using Library.Infrastructure.Identity;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Library.Api.Auth;

/// <summary>Adapts the JWT claims of the current HTTP request to the business layer's <see cref="ICurrentUser"/>.</summary>
public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private System.Security.Claims.ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public long? UserId =>
        long.TryParse(Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)
            ? id
            : null;

    public string? Role => Principal?.FindFirst(JwtTokenService.RoleClaim)?.Value;

    public bool IsStaff => RoleNames.IsStaff(Role);

    public long RequireUserId() =>
        UserId ?? throw new InvalidOperationException("No authenticated user on this request; is the endpoint protected?");
}
