using FluentValidation;
using Library.Application.Common.Exceptions;
using Library.Application.Common.Interfaces;
using Library.Domain.Identity;

namespace Library.Application.Identity;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);

    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    Task<UserDto> GetCurrentUserAsync(CancellationToken cancellationToken);
}

/// <summary>Registration and login use cases. Self-registration always creates a Member (never staff).</summary>
public sealed class AuthService(
    IUserRepository users,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IValidator<RegisterRequest> registerValidator,
    IValidator<LoginRequest> loginValidator) : IAuthService
{
    // A valid BCrypt hash of a random value. Verifying against it when the email is unknown makes
    // "unknown email" and "wrong password" take the same time, so response timing can't reveal accounts.
    private const string TimingEqualizerHash = "$2a$12$cDsAy/Ur01KmLGSjkvPkKOhrZMW/nXxyVc4RyYeBUuWovQEMr1.hO";

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        await registerValidator.ValidateAndThrowAsync(request, cancellationToken);

        if (await users.EmailExistsAsync(request.Email, cancellationToken))
        {
            throw new ConflictException("An account with this email already exists.");
        }

        var user = new User(request.Email, passwordHasher.Hash(request.Password), request.FirstName, request.LastName, Role.MemberId);
        users.Add(user);
        await unitOfWork.SaveChangesAsync(cancellationToken); // a concurrent duplicate still fails on the UNIQUE index → 409

        return CreateResponse(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        await loginValidator.ValidateAndThrowAsync(request, cancellationToken);

        var user = await users.GetByEmailAsync(request.Email, cancellationToken);
        var passwordMatches = passwordHasher.Verify(request.Password, user?.PasswordHash ?? TimingEqualizerHash);

        if (user is null || !passwordMatches || !user.IsActive)
        {
            throw new AuthenticationFailedException();
        }

        return CreateResponse(user);
    }

    public async Task<UserDto> GetCurrentUserAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        return await users.GetDtoByIdAsync(userId, cancellationToken) ?? throw new NotFoundException("User", userId);
    }

    private AuthResponse CreateResponse(User user)
    {
        var token = tokenService.CreateAccessToken(user);
        return new AuthResponse(token.Token, token.ExpiresAt, UserDto.FromEntity(user));
    }
}
