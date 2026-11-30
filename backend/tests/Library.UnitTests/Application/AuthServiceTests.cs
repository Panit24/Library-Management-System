using FluentValidation;
using Library.Application.Common.Exceptions;
using Library.Application.Common.Interfaces;
using Library.Application.Identity;
using Library.Domain.Identity;
using NSubstitute;

namespace Library.UnitTests.Application;

/// <summary>AuthService business rules with every dependency faked (no database, no crypto cost).</summary>
public class AuthServiceTests
{
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IPasswordHasher _hasher = Substitute.For<IPasswordHasher>();
    private readonly ITokenService _tokens = Substitute.For<ITokenService>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _tokens.CreateAccessToken(Arg.Any<User>()).Returns(new AccessToken("token", DateTimeOffset.UtcNow.AddHours(1)));
        _hasher.Hash(Arg.Any<string>()).Returns("hashed");
        var validators = new ServiceValidators();
        _sut = new AuthService(_users, _hasher, _tokens, _unitOfWork, _currentUser, validators.Register, validators.Login);
    }

    [Fact]
    public async Task Register_creates_member_with_hashed_password_and_saves()
    {
        var response = await _sut.RegisterAsync(new RegisterRequest("ann@x.com", "Secret123", "Ann", "Lee"), default);

        response.User.Role.ShouldBe(RoleNames.Member);
        _users.Received(1).Add(Arg.Is<User>(u => u.PasswordHash == "hashed" && u.RoleId == Role.MemberId));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Register_rejects_duplicate_email_without_saving()
    {
        _users.EmailExistsAsync("ann@x.com", Arg.Any<CancellationToken>()).Returns(true);

        await Should.ThrowAsync<ConflictException>(() => _sut.RegisterAsync(new RegisterRequest("ann@x.com", "Secret123", "Ann", "Lee"), default));
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("password")]   // no digit
    [InlineData("12345678")]   // no letter
    [InlineData("abc1")]       // too short
    public async Task Register_rejects_weak_passwords(string password) =>
        await Should.ThrowAsync<ValidationException>(() => _sut.RegisterAsync(new RegisterRequest("ann@x.com", password, "Ann", "Lee"), default));

    [Fact]
    public async Task Login_with_unknown_email_still_runs_password_verification_to_equalize_timing()
    {
        _users.GetByEmailAsync("ghost@x.com", Arg.Any<CancellationToken>()).Returns((User?)null);

        await Should.ThrowAsync<AuthenticationFailedException>(() => _sut.LoginAsync(new LoginRequest("ghost@x.com", "whatever1"), default));
        _hasher.Received(1).Verify("whatever1", Arg.Is<string>(h => h.StartsWith("$2a$", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Login_rejects_inactive_user_even_with_correct_password()
    {
        var user = new User("ann@x.com", "hash", "Ann", "Lee", Role.MemberId);
        user.Deactivate();
        _users.GetByEmailAsync("ann@x.com", Arg.Any<CancellationToken>()).Returns(user);
        _hasher.Verify("Secret123", "hash").Returns(true);

        await Should.ThrowAsync<AuthenticationFailedException>(() => _sut.LoginAsync(new LoginRequest("ann@x.com", "Secret123"), default));
    }

    [Fact]
    public async Task Login_returns_token_for_valid_credentials()
    {
        var user = new User("ann@x.com", "hash", "Ann", "Lee", Role.LibrarianId);
        _users.GetByEmailAsync("ann@x.com", Arg.Any<CancellationToken>()).Returns(user);
        _hasher.Verify("Secret123", "hash").Returns(true);

        var response = await _sut.LoginAsync(new LoginRequest("ann@x.com", "Secret123"), default);

        response.AccessToken.ShouldBe("token");
        response.User.Role.ShouldBe(RoleNames.Librarian);
    }
}
