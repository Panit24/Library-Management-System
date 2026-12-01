using Library.Domain.Catalog;

namespace Library.Application.Catalog;

public interface IBookRepository
{
    /// <summary>Tracked aggregate with authors, categories and (non-deleted) copies, for modification.</summary>
    Task<Book?> GetForUpdateAsync(long id, CancellationToken cancellationToken);

    Task<BookCopy?> GetCopyForUpdateAsync(long copyId, CancellationToken cancellationToken);

    void Add(Book book);

    /// <summary>Read model for the details page (projection, no tracking).</summary>
    Task<BookDetailsDto?> GetDetailsAsync(long id, CancellationToken cancellationToken);

    /// <summary>Server-side search, filtering, sorting and pagination (Phase 6).</summary>
    Task<Common.Models.PagedResult<BookSummaryDto>> SearchAsync(BookSearchCriteria criteria, CancellationToken cancellationToken);
}
