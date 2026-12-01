using System.Linq.Expressions;
using Library.Application.Circulation;
using Library.Application.Common.Models;
using Library.Domain.Catalog;
using Library.Domain.Circulation;
using Microsoft.EntityFrameworkCore;

namespace Library.Infrastructure.Persistence.Repositories;

internal sealed class LoanRepository(LibraryDbContext context) : ILoanRepository
{
    private const string Escape = @"\";

    // ---- Pessimistic locking (raw SQL is the only way to express FOR UPDATE [SKIP LOCKED]) -----------------
    // FromSql is still parameterized: interpolated values become @p0, @p1... never string concatenation.
    // The queries are NOT composed with further LINQ (PostgreSQL forbids FOR UPDATE inside a subquery wrapper),
    // hence IgnoreQueryFilters() + an explicit "deleted_at IS NULL" in the SQL itself.

    public Task LockUserAsync(long userId, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM users WHERE id = {userId} FOR UPDATE", cancellationToken);

    public async Task<BookCopy?> ClaimAvailableCopyAsync(long bookId, CancellationToken cancellationToken) =>
        (await context.BookCopies.FromSqlInterpolated($"""
            SELECT * FROM book_copies
            WHERE book_id = {bookId} AND status = 'Available' AND deleted_at IS NULL
            ORDER BY id
            LIMIT 1
            FOR UPDATE SKIP LOCKED
            """).IgnoreQueryFilters().ToListAsync(cancellationToken)).FirstOrDefault();

    public async Task<BookCopy?> LockCopyAsync(long copyId, CancellationToken cancellationToken) =>
        (await context.BookCopies.FromSqlInterpolated(
            $"SELECT * FROM book_copies WHERE id = {copyId} AND deleted_at IS NULL FOR UPDATE")
            .IgnoreQueryFilters().ToListAsync(cancellationToken)).FirstOrDefault();

    public async Task<BookCopy?> LockCopyByBarcodeAsync(string barcode, CancellationToken cancellationToken)
    {
        var normalized = barcode.Trim().ToUpperInvariant();
        return (await context.BookCopies.FromSqlInterpolated(
            $"SELECT * FROM book_copies WHERE barcode = {normalized} AND deleted_at IS NULL FOR UPDATE")
            .IgnoreQueryFilters().ToListAsync(cancellationToken)).FirstOrDefault();
    }

    public async Task<Loan?> LockLoanAsync(long loanId, CancellationToken cancellationToken) =>
        (await context.Loans.FromSqlInterpolated($"SELECT * FROM loans WHERE id = {loanId} FOR UPDATE")
            .ToListAsync(cancellationToken)).FirstOrDefault();

    // ---- Rule checks ----------------------------------------------------------------------------------------

    public Task<bool> BookExistsAsync(long bookId, CancellationToken cancellationToken) =>
        context.Books.AnyAsync(b => b.Id == bookId, cancellationToken);

    public Task<int> CountActiveLoansAsync(long userId, CancellationToken cancellationToken) =>
        context.Loans.CountAsync(l => l.BorrowerId == userId && l.Status == LoanStatus.Active, cancellationToken);

    public Task<bool> HasActiveLoanForBookAsync(long userId, long bookId, CancellationToken cancellationToken) =>
        context.Loans.AnyAsync(l => l.BorrowerId == userId && l.BookId == bookId && l.Status == LoanStatus.Active, cancellationToken);

    public void Add(Loan loan) => context.Loans.Add(loan);

    // ---- Read models ----------------------------------------------------------------------------------------

    public Task<LoanDto?> GetDtoAsync(long loanId, DateTimeOffset now, CancellationToken cancellationToken) =>
        History().Where(l => l.Id == loanId).Select(ToDto(now)).FirstOrDefaultAsync(cancellationToken);

    public Task<PagedResult<LoanDto>> SearchAsync(LoanSearchCriteria criteria, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var query = History();

        if (criteria.UserId is long userId)
        {
            query = query.Where(l => l.BorrowerId == userId);
        }

        if (criteria.BookId is long bookId)
        {
            query = query.Where(l => l.BookId == bookId);
        }

        query = criteria.Status switch
        {
            LoanDisplayStatus.Returned => query.Where(l => l.Status == LoanStatus.Returned),
            LoanDisplayStatus.Overdue => query.Where(l => l.Status == LoanStatus.Active && l.DueAt < now),
            LoanDisplayStatus.Active => query.Where(l => l.Status == LoanStatus.Active && l.DueAt >= now),
            _ => query,
        };

        if (criteria.From is DateTimeOffset from)
        {
            query = query.Where(l => l.BorrowedAt >= from);
        }

        if (criteria.To is DateTimeOffset to)
        {
            query = query.Where(l => l.BorrowedAt < to);
        }

        if (!string.IsNullOrWhiteSpace(criteria.Q))
        {
            var text = criteria.Q.ToContainsPattern();
            query = query.Where(l =>
                EF.Functions.ILike(l.Book!.Title, text, Escape)
                || EF.Functions.ILike(l.Book.Isbn, text, Escape)
                || EF.Functions.ILike(l.Copy!.Barcode, text, Escape)
                || EF.Functions.ILike(l.Borrower!.Email, text, Escape)
                || EF.Functions.ILike(l.Borrower.FirstName + " " + l.Borrower.LastName, text, Escape));
        }

        IOrderedQueryable<Loan> ordered = criteria.Sort?.ToLowerInvariant() switch
        {
            "oldest" => query.OrderBy(l => l.BorrowedAt).ThenBy(l => l.Id),
            "due_asc" => query.OrderBy(l => l.DueAt).ThenBy(l => l.Id),
            _ => query.OrderByDescending(l => l.BorrowedAt).ThenByDescending(l => l.Id),
        };

        return ordered.Select(ToDto(now)).ToPagedResultAsync(criteria.Page, criteria.PageSize, cancellationToken);
    }

    // History must include loans of books/copies that were later withdrawn (soft-deleted): ignore the filters.
    private IQueryable<Loan> History() => History(context);

    internal static IQueryable<Loan> History(LibraryDbContext context) => context.Loans.AsNoTracking().IgnoreQueryFilters();

    internal static Expression<Func<Loan, LoanDto>> ToDto(DateTimeOffset now) => l => new LoanDto(
        l.Id,
        l.BookId,
        l.Book!.Title,
        l.Book.Isbn,
        l.CopyId,
        l.Copy!.Barcode,
        l.BorrowerId,
        l.Borrower!.FirstName + " " + l.Borrower.LastName,
        l.Borrower.Email,
        l.IssuedById,
        l.IssuedBy!.FirstName + " " + l.IssuedBy.LastName,
        l.ReturnedToId,
        l.ReturnedTo == null ? null : l.ReturnedTo.FirstName + " " + l.ReturnedTo.LastName,
        l.BorrowedAt,
        l.DueAt,
        l.ReturnedAt,
        l.Status == LoanStatus.Returned ? LoanDisplayStatus.Returned
            : l.DueAt < now ? LoanDisplayStatus.Overdue
            : LoanDisplayStatus.Active);
}
