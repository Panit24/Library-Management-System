using Library.Application.Identity;
using Microsoft.Extensions.Options;

namespace Library.Infrastructure.Identity;

/// <summary>
/// BCrypt: a deliberately SLOW, salted hash. The salt is random per password and stored inside the hash,
/// so equal passwords produce different hashes and rainbow tables are useless.
/// </summary>
public sealed class BcryptPasswordHasher(IOptions<PasswordHashingOptions> options) : IPasswordHasher
{
    public string Hash(string password) =>
        BCrypt.Net.BCrypt.HashPassword(password, options.Value.WorkFactor);

    public bool Verify(string password, string passwordHash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, passwordHash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false; // corrupted / non-BCrypt hash: treat as a failed login, never as a server error
        }
    }
}
