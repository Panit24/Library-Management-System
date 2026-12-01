using Library.Domain.Identity;
using Library.Infrastructure.Identity;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Library.UnitTests.Infrastructure;

public class BcryptPasswordHasherTests
{
    private readonly BcryptPasswordHasher _hasher = new(Options.Create(new PasswordHashingOptions { WorkFactor = 4 }));

    [Fact]
    public void Hash_is_salted_and_verifiable()
    {
        var first = _hasher.Hash("Secret123");
        var second = _hasher.Hash("Secret123");

        first.ShouldStartWith("$2");
        first.ShouldNotBe(second); // random salt: same password, different hashes
        _hasher.Verify("Secret123", first).ShouldBeTrue();
        _hasher.Verify("secret123", first).ShouldBeFalse();
    }

    [Fact]
    public void Corrupted_hash_is_a_failed_login_not_an_exception() =>
        _hasher.Verify("Secret123", "not-a-bcrypt-hash").ShouldBeFalse();
}

public class JwtTokenServiceTests
{
    private readonly JwtOptions _options = new() { SigningKey = "unit-test-signing-key-that-is-long-enough!!", ExpiryMinutes = 30 };
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.UtcNow);

    [Fact]
    public async Task Token_contains_identity_and_role_claims_and_validates_with_the_same_key()
    {
        var user = new User("ann@x.com", "hash", "Ann", "Lee", Role.LibrarianId);
        var token = new JwtTokenService(Options.Create(_options), _clock).CreateAccessToken(user);

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Token, new TokenValidationParameters
        {
            ValidIssuer = _options.Issuer,
            ValidAudience = _options.Audience,
            IssuerSigningKey = JwtTokenService.CreateSigningKey(_options.SigningKey),
        });

        result.IsValid.ShouldBeTrue();
        result.Claims["role"].ShouldBe(RoleNames.Librarian);
        result.Claims["email"].ShouldBe("ann@x.com");
        result.Claims["name"].ShouldBe("Ann Lee");
        token.ExpiresAt.ShouldBe(_clock.GetUtcNow().AddMinutes(30));
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected()
    {
        var token = new JwtTokenService(Options.Create(_options), _clock).CreateAccessToken(new User("a@x.com", "h", "A", "B", Role.MemberId));

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Token, new TokenValidationParameters
        {
            ValidIssuer = _options.Issuer,
            ValidAudience = _options.Audience,
            IssuerSigningKey = JwtTokenService.CreateSigningKey("a-completely-different-signing-key-of-32+-bytes"),
        });

        result.IsValid.ShouldBeFalse();
    }
}
