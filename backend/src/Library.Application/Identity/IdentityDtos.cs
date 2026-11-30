using Library.Application.Common.Models;
using Library.Domain.Identity;

namespace Library.Application.Identity;

// ---- Requests (input DTOs) -----------------------------------------------------------------------------

public sealed record RegisterRequest(string Email, string Password, string FirstName, string LastName);

public sealed record LoginRequest(string Email, string Password);

/// <summary>Admin-only: create an account with any role (e.g. a new librarian).</summary>
public sealed record CreateUserRequest(string Email, string Password, string FirstName, string LastName, string Role);

/// <summary>Admin-only partial update: change role and/or activate/deactivate.</summary>
public sealed record UpdateUserRequest(string? Role, bool? IsActive);

public sealed record UserSearchCriteria(
    string? Search = null,
    string? Role = null,
    bool? IsActive = null,
    int Page = 1,
    int PageSize = Paging.DefaultPageSize) : IPagedQuery;

// ---- Responses (output DTOs: entities are never serialized directly) ------------------------------------

public sealed record UserDto(
    long Id,
    string Email,
    string FirstName,
    string LastName,
    string FullName,
    string Role,
    bool IsActive,
    DateTimeOffset CreatedAt)
{
    public static UserDto FromEntity(User user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return new UserDto(
            user.Id, user.Email, user.FirstName, user.LastName, user.FullName,
            RoleNames.FromId(user.RoleId), user.IsActive, user.CreatedAt);
    }
}

public sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, UserDto User);
