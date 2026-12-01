using Library.Domain.Common;

namespace Library.Application.Common.Interfaces;

/// <summary>
/// Generic persistence for small reference tables (authors, publishers, categories, shelves) whose
/// needs are identical. Rich aggregates (books, loans, users) get intent-revealing repositories instead.
/// Uniqueness and "still in use" rules are enforced by database constraints (translated to 409 by the unit of work).
/// </summary>
public interface ILookupRepository<T>
    where T : Entity
{
    Task<T?> GetByIdAsync(long id, CancellationToken cancellationToken);

    Task<List<T>> GetByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken cancellationToken);

    Task<List<T>> ListAsync(CancellationToken cancellationToken);

    void Add(T entity);

    void Remove(T entity);
}
