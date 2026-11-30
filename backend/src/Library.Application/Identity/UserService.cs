using FluentValidation;
using Library.Application.Common.Exceptions;
using Library.Application.Common.Interfaces;
using Library.Application.Common.Models;
using Library.Domain.Identity;

namespace Library.Application.Identity;

public interface IUserService
{
    Task<PagedResult<UserDto>> SearchAsync(UserSearchCriteria criteria, CancellationToken cancellationToken);

    Task<UserDto> GetByIdAsync(long id, CancellationToken cancellationToken);

    Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken);

    Task<UserDto> UpdateAsync(long id, UpdateUserRequest request, CancellationToken cancellationToken);
}

/// <summary>User administration (staff can look users up; only admins create/modify accounts - enforced by policies).</summary>
public sealed class UserService(
    IUserRepository users,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IValidator<UserSearchCriteria> searchValidator,
    IValidator<CreateUserRequest> createValidator,
    IValidator<UpdateUserRequest> updateValidator) : IUserService
{
    public async Task<PagedResult<UserDto>> SearchAsync(UserSearchCriteria criteria, CancellationToken cancellationToken)
    {
        await searchValidator.ValidateAndThrowAsync(criteria, cancellationToken);
        return await users.SearchAsync(criteria, cancellationToken);
    }

    public async Task<UserDto> GetByIdAsync(long id, CancellationToken cancellationToken) =>
        await users.GetDtoByIdAsync(id, cancellationToken) ?? throw new NotFoundException("User", id);

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        await createValidator.ValidateAndThrowAsync(request, cancellationToken);

        if (await users.EmailExistsAsync(request.Email, cancellationToken))
        {
            throw new ConflictException("An account with this email already exists.");
        }

        var user = new User(request.Email, passwordHasher.Hash(request.Password), request.FirstName, request.LastName, RoleNames.ToId(request.Role));
        users.Add(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return UserDto.FromEntity(user);
    }

    public async Task<UserDto> UpdateAsync(long id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        await updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        var user = await users.GetByIdAsync(id, cancellationToken) ?? throw new NotFoundException("User", id);

        // Guard rail: an admin must not lock themselves out (last-admin protection, simplified).
        if (user.Id == currentUser.RequireUserId()
            && (request.IsActive == false || (request.Role is not null && request.Role != RoleNames.Admin)))
        {
            throw new ConflictException("You cannot deactivate or demote your own account.");
        }

        if (request.Role is not null)
        {
            user.ChangeRole(RoleNames.ToId(request.Role));
        }

        if (request.IsActive is bool isActive)
        {
            if (isActive)
            {
                user.Activate();
            }
            else
            {
                user.Deactivate();
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return UserDto.FromEntity(user);
    }
}
