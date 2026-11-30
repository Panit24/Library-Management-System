namespace Library.Infrastructure.Identity;

/// <summary>JWT settings. The signing key is a SECRET: supplied by user-secrets / environment variables, never committed.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "library-management-system";

    public string Audience { get; set; } = "library-management-system-clients";

    /// <summary>HMAC-SHA256 key; at least 32 bytes (256 bits).</summary>
    public string SigningKey { get; set; } = string.Empty;

    public int ExpiryMinutes { get; set; } = 60;
}

public sealed class PasswordHashingOptions
{
    public const string SectionName = "PasswordHashing";

    /// <summary>BCrypt cost: each +1 doubles the work. 12 ≈ 250 ms per hash on a laptop (tests lower it for speed).</summary>
    public int WorkFactor { get; set; } = 12;
}
