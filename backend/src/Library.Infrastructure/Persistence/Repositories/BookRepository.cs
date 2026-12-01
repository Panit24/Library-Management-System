using System.Linq.Expressions;
using Library.Application.Catalog;
using Library.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace Library.Infrastructure.Persistence.Repositories;

internal sealed partial class BookRepository(LibraryDbContext context) : IBookRepository
{
    public Task<Book?> GetForUpdateAsync(long id, CancellationToken cancellationToken) =>
        context.Books
            .Include(b => b.Authors)
            .Include(b => b.Categories)
            .Include(b => b.Copies)
            .AsSplitQuery() // 3 collections: avoid a cartesian-product JOIN
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public async Task<BookCopy?> LockCopyForUpdateAsync(long copyId, CancellationToken cancellationToken) =>
        (await context.BookCopies.FromSqlInterpolated(
            $"SELECT * FROM book_copies WHERE id = {copyId} AND deleted_at IS NULL FOR UPDATE")
            .IgnoreQueryFilters().ToListAsync(cancellationToken)).FirstOrDefault();

    public Task LockCopiesOfBookAsync(long bookId, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM book_copies WHERE book_id = {bookId} AND deleted_at IS NULL ORDER BY id FOR UPDATE", cancellationToken);

    public void Add(Book book) => context.Books.Add(book);

    public Task<BookDetailsDto?> GetDetailsAsync(long id, CancellationToken cancellationToken) =>
        context.Books.AsNoTracking().Where(b => b.Id == id).Select(ToDetails).FirstOrDefaultAsync(cancellationToken);

    // Projection = EF translates this into SQL that reads only the columns needed by the DTO.
    // Soft-deleted copies are excluded automatically by the global query filter (also inside navigations).
    private static readonly Expression<Func<Book, BookDetailsDto>> ToDetails = b => new BookDetailsDto(
        b.Id,
        b.Isbn,
        b.Title,
        b.Description,
        b.PublicationYear,
        new PublisherDto(b.Publisher!.Id, b.Publisher.Name),
        b.Authors.OrderBy(a => a.AuthorOrder)
            .Select(a => new AuthorDto(
                a.Author!.Id,
                a.Author.FirstName,
                a.Author.LastName,
                a.Author.FirstName == null ? a.Author.LastName : a.Author.FirstName + " " + a.Author.LastName))
            .ToList(),
        b.Categories.OrderBy(c => c.Name).Select(c => new CategoryDto(c.Id, c.Name, c.Slug)).ToList(),
        b.Copies.Count(),
        b.Copies.Count(c => c.Status == CopyStatus.Available),
        b.Copies.Any(c => c.Status == CopyStatus.Available) ? BookAvailability.Available : BookAvailability.Unavailable,
        b.Copies.OrderBy(c => c.Barcode)
            .Select(c => new BookCopyDto(c.Id, c.Barcode, c.Status, c.ShelfId, c.Shelf!.Code, c.Shelf.Name, c.AcquiredOn))
            .ToList(),
        b.CreatedAt,
        b.UpdatedAt);
}
