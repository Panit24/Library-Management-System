using Library.Application.Common.Models;
using Library.Application.Identity;
using Library.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Library.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(LibraryDbContext context) : IUserRepository
{
    public Task<User?> GetByIdAsync(long id, CancellationToken cancellationToken) =>
        context.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken) =>
        context.Users.FirstOrDefaultAsync(u => u.Email == email.Trim(), cancellationToken); // citext: case-insensitive

    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken) =>
        context.Users.AnyAsync(u => u.Email == email.Trim(), cancellationToken);

    public void Add(User user) => context.Users.Add(user);

    public Task<UserDto?> GetDtoByIdAsync(long id, CancellationToken cancellationToken) =>
        context.Users.AsNoTracking().Where(u => u.Id == id).Select(ToDto).FirstOrDefaultAsync(cancellationToken);

    public Task<PagedResult<UserDto>> SearchAsync(UserSearchCriteria criteria, CancellationToken cancellationToken)
    {
        var query = context.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(criteria.Search))
        {
            var pattern = criteria.Search.ToContainsPattern();
            query = query.Where(u =>
                EF.Functions.ILike(u.Email, pattern, @"\")
                || EF.Functions.ILike(u.FirstName + " " + u.LastName, pattern, @"\"));
        }

        if (criteria.Role is not null)
        {
            var roleId = RoleNames.ToId(criteria.Role);
            query = query.Where(u => u.RoleId == roleId);
        }

        if (criteria.IsActive is bool isActive)
        {
            query = query.Where(u => u.IsActive == isActive);
        }

        return query
            .OrderBy(u => u.LastName).ThenBy(u => u.FirstName).ThenBy(u => u.Id)
            .Select(ToDto)
            .ToPagedResultAsync(criteria.Page, criteria.PageSize, cancellationToken);
    }

    // Projection straight to the DTO: only the needed columns are read, and the hash never leaves the database layer.
    private static readonly System.Linq.Expressions.Expression<Func<User, UserDto>> ToDto = u => new UserDto(
        u.Id, u.Email, u.FirstName, u.LastName, u.FirstName + " " + u.LastName, u.Role!.Name, u.IsActive, u.CreatedAt);
}
