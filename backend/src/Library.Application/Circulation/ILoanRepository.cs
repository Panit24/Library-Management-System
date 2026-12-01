using Library.Application.Common.Models;
using Library.Domain.Catalog;
using Library.Domain.Circulation;

namespace Library.Application.Circulation;

/// <summary>
/// Persistence for loans, including the PESSIMISTIC row locks that make borrowing safe under concurrency.
/// Every Lock*/Claim* method must be called inside <c>IUnitOfWork.ExecuteInTransactionAsync</c>.
/// </summary>
public interface ILoanRepository
{
    /// <summary>SELECT ... FOR UPDATE on the user row: serializes one user's borrowing so limits can't be raced.</summary>
    Task LockUserAsync(long userId, CancellationToken cancellationToken);

    /// <summary>
    /// Claims one Available copy of the title with FOR UPDATE SKIP LOCKED: concurrent borrowers each get a
    /// DIFFERENT copy (or none) instead of waiting for each other. Returns null when no copy is free.
    /// </summary>
    Task<BookCopy?> ClaimAvailableCopyAsync(long bookId, CancellationToken cancellationToken);

    /// <summary>Locks a specific copy (FOR UPDATE, waits if another transaction holds it).</summary>
    Task<BookCopy?> LockCopyAsync(long copyId, CancellationToken cancellationToken);

    Task<BookCopy?> LockCopyByBarcodeAsync(string barcode, CancellationToken cancellationToken);

    Task<Loan?> LockLoanAsync(long loanId, CancellationToken cancellationToken);

    Task<bool> BookExistsAsync(long bookId, CancellationToken cancellationToken);

    Task<int> CountActiveLoansAsync(long userId, CancellationToken cancellationToken);

    Task<bool> HasActiveLoanForBookAsync(long userId, long bookId, CancellationToken cancellationToken);

    void Add(Loan loan);

    Task<LoanDto?> GetDtoAsync(long loanId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<PagedResult<LoanDto>> SearchAsync(LoanSearchCriteria criteria, DateTimeOffset now, CancellationToken cancellationToken);
}
