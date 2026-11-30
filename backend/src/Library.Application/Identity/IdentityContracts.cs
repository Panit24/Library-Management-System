using Library.Domain.Identity;

namespace Library.Application.Identity;

// ---- Ports implemented by the Infrastructure layer ------------------------------------------------------

public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string passwordHash);
}

public interface ITokenService
{
    AccessToken CreateAccessToken(User user);
}

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

public interface IUserRepository
{
    Task<User?> GetByIdAsync(long id, CancellationToken cancellationToken);

    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken);

    void Add(User user);

    Task<UserDto?> GetDtoByIdAsync(long id, CancellationToken cancellationToken);

    Task<Common.Models.PagedResult<UserDto>> SearchAsync(UserSearchCriteria criteria, CancellationToken cancellationToken);
}
