using Library.Domain.Catalog;

namespace Library.Application.Catalog;

public interface IBookRepository
{
    /// <summary>Tracked aggregate with authors, categories and (non-deleted) copies, for modification.</summary>
    Task<Book?> GetForUpdateAsync(long id, CancellationToken cancellationToken);

    /// <summary>
    /// Loads a copy with SELECT … FOR UPDATE (inside a transaction): staff edits serialize with borrowing, so a
    /// status change can never be based on a stale "Available" while a loan is being opened.
    /// </summary>
    Task<BookCopy?> LockCopyForUpdateAsync(long copyId, CancellationToken cancellationToken);

    /// <summary>Locks every copy of a title (ordered by id, so concurrent lockers never deadlock).</summary>
    Task LockCopiesOfBookAsync(long bookId, CancellationToken cancellationToken);

    void Add(Book book);

    /// <summary>Read model for the details page (projection, no tracking).</summary>
    Task<BookDetailsDto?> GetDetailsAsync(long id, CancellationToken cancellationToken);

    /// <summary>Server-side search, filtering, sorting and pagination (Phase 6).</summary>
    Task<Common.Models.PagedResult<BookSummaryDto>> SearchAsync(BookSearchCriteria criteria, CancellationToken cancellationToken);
}
