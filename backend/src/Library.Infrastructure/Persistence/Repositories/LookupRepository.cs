using Library.Application.Common.Interfaces;
using Library.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Library.Infrastructure.Persistence.Repositories;

internal sealed class LookupRepository<T>(LibraryDbContext context) : ILookupRepository<T>
    where T : Entity
{
    public Task<T?> GetByIdAsync(long id, CancellationToken cancellationToken) =>
        context.Set<T>().FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public Task<List<T>> GetByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken cancellationToken) =>
        context.Set<T>().Where(e => ids.Contains(e.Id)).ToListAsync(cancellationToken);

    public Task<List<T>> ListAsync(CancellationToken cancellationToken) =>
        context.Set<T>().AsNoTracking().ToListAsync(cancellationToken);

    public void Add(T entity) => context.Set<T>().Add(entity);

    public void Remove(T entity) => context.Set<T>().Remove(entity);
}
