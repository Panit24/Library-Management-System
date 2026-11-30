namespace Library.Application.Common.Interfaces;

/// <summary>
/// Commits the changes made through repositories as ONE database transaction. Database constraint
/// violations (unique / foreign key / check) are translated to <c>ConflictException</c> so the business
/// layer never sees provider-specific exceptions.
/// </summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs <paramref name="operation"/> inside an explicit transaction (needed when rows are locked with
    /// SELECT ... FOR UPDATE before being changed), saves, and commits; rolls back on any exception.
    /// </summary>
    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default);
}
