using FluentValidation;
using Library.Application.Common.Exceptions;
using Library.Application.Common.Interfaces;
using Library.Application.Common.Models;
using Library.Application.Common.Validation;
using Library.Domain.Catalog;

namespace Library.Application.Catalog;

public interface IBookService
{
    Task<PagedResult<BookSummaryDto>> SearchAsync(BookSearchCriteria criteria, CancellationToken ct);

    Task<BookDetailsDto> GetAsync(long id, CancellationToken ct);

    Task<BookDetailsDto> CreateAsync(CreateBookRequest request, CancellationToken ct);

    Task<BookDetailsDto> UpdateAsync(long id, UpdateBookRequest request, CancellationToken ct);

    Task DeleteAsync(long id, CancellationToken ct);

    Task<BookDetailsDto> AddCopyAsync(long bookId, NewCopyRequest request, CancellationToken ct);

    Task<BookDetailsDto> UpdateCopyAsync(long copyId, UpdateCopyRequest request, CancellationToken ct);

    Task DeleteCopyAsync(long copyId, CancellationToken ct);
}

/// <summary>Inventory use cases: titles, their authors/categories, and physical copies on shelves.</summary>
public sealed class BookService(
    IBookRepository books,
    ILookupRepository<Publisher> publishers,
    ILookupRepository<Author> authors,
    ILookupRepository<Category> categories,
    ILookupRepository<Shelf> shelves,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    IValidator<BookSearchCriteria> searchValidator,
    IValidator<CreateBookRequest> createValidator,
    IValidator<UpdateBookRequest> updateValidator,
    IValidator<NewCopyRequest> newCopyValidator,
    IValidator<UpdateCopyRequest> updateCopyValidator) : IBookService
{
    public async Task<PagedResult<BookSummaryDto>> SearchAsync(BookSearchCriteria criteria, CancellationToken ct)
    {
        await searchValidator.ValidateAndThrowAsync(criteria, ct);
        return await books.SearchAsync(criteria, ct);
    }

    public async Task<BookDetailsDto> GetAsync(long id, CancellationToken ct) =>
        await books.GetDetailsAsync(id, ct) ?? throw new NotFoundException("Book", id);

    public async Task<BookDetailsDto> CreateAsync(CreateBookRequest request, CancellationToken ct)
    {
        await createValidator.ValidateAndThrowAsync(request, ct);
        await EnsurePublisherExistsAsync(request.PublisherId, ct);
        await EnsureAuthorsExistAsync(request.AuthorIds, ct);
        var bookCategories = await LoadCategoriesAsync(request.CategoryIds, ct);

        var book = new Book(request.Isbn, request.Title, request.PublisherId, request.PublicationYear, request.Description);
        book.SetAuthors(request.AuthorIds);
        book.SetCategories(bookCategories);

        foreach (var copy in request.Copies ?? [])
        {
            await EnsureShelfExistsAsync(copy.ShelfId, ct);
            book.AddCopy(copy.Barcode, copy.ShelfId, copy.AcquiredOn ?? Today());
        }

        books.Add(book);
        await unitOfWork.SaveChangesAsync(ct); // duplicate ISBN / barcode → 409 via constraint translation
        return await GetAsync(book.Id, ct);
    }

    public async Task<BookDetailsDto> UpdateAsync(long id, UpdateBookRequest request, CancellationToken ct)
    {
        await updateValidator.ValidateAndThrowAsync(request, ct);
        var book = await books.GetForUpdateAsync(id, ct) ?? throw new NotFoundException("Book", id);
        await EnsurePublisherExistsAsync(request.PublisherId, ct);
        await EnsureAuthorsExistAsync(request.AuthorIds, ct);
        var bookCategories = await LoadCategoriesAsync(request.CategoryIds, ct);

        book.UpdateDetails(request.Isbn, request.Title, request.PublisherId, request.PublicationYear, request.Description);
        book.SetAuthors(request.AuthorIds);
        book.SetCategories(bookCategories);

        await unitOfWork.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(long id, CancellationToken ct) =>
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            // Lock the copies FIRST, then load them: the "no copy on loan" check sees committed state and a
            // concurrent borrow waits (or is refused) instead of racing the delete.
            await books.LockCopiesOfBookAsync(id, token);
            var book = await books.GetForUpdateAsync(id, token) ?? throw new NotFoundException("Book", id);
            book.MarkDeleted(clock.GetUtcNow()); // domain rule: refused while a copy is on loan (→ 409)
            return book;
        }, ct);

    public async Task<BookDetailsDto> AddCopyAsync(long bookId, NewCopyRequest request, CancellationToken ct)
    {
        await newCopyValidator.ValidateAndThrowAsync(request, ct);
        var book = await books.GetForUpdateAsync(bookId, ct) ?? throw new NotFoundException("Book", bookId);
        await EnsureShelfExistsAsync(request.ShelfId, ct);

        book.AddCopy(request.Barcode, request.ShelfId, request.AcquiredOn ?? Today());
        await unitOfWork.SaveChangesAsync(ct);
        return await GetAsync(bookId, ct);
    }

    public async Task<BookDetailsDto> UpdateCopyAsync(long copyId, UpdateCopyRequest request, CancellationToken ct)
    {
        await updateCopyValidator.ValidateAndThrowAsync(request, ct);
        await EnsureShelfExistsAsync(request.ShelfId, ct);

        var copy = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            // Row lock: same lock borrowing takes, so this sees the copy's CURRENT status (never a stale "Available").
            var locked = await books.LockCopyForUpdateAsync(copyId, token) ?? throw new NotFoundException("Copy", copyId);
            locked.MoveToShelf(request.ShelfId);
            if (locked.Status != request.Status)
            {
                locked.ChangeStatus(request.Status); // domain rule: a copy on loan can't be changed (→ 409)
            }

            return locked;
        }, ct);

        return await GetAsync(copy.BookId, ct);
    }

    public async Task DeleteCopyAsync(long copyId, CancellationToken ct)
    {
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var copy = await books.LockCopyForUpdateAsync(copyId, token) ?? throw new NotFoundException("Copy", copyId);
            copy.MarkDeleted(clock.GetUtcNow()); // domain rule: refused while on loan (→ 409)
            return copy;
        }, ct);
    }

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    private async Task EnsurePublisherExistsAsync(long publisherId, CancellationToken ct)
    {
        if (await publishers.GetByIdAsync(publisherId, ct) is null)
        {
            throw ValidationFailures.For("PublisherId", $"Publisher {publisherId} does not exist.");
        }
    }

    private async Task EnsureAuthorsExistAsync(IReadOnlyList<long> authorIds, CancellationToken ct)
    {
        var found = (await authors.GetByIdsAsync(authorIds, ct)).Select(a => a.Id).ToHashSet();
        var missing = authorIds.Where(id => !found.Contains(id)).ToList();
        if (missing.Count > 0)
        {
            throw ValidationFailures.For("AuthorIds", $"Unknown author id(s): {string.Join(", ", missing)}.");
        }
    }

    private async Task<List<Category>> LoadCategoriesAsync(IReadOnlyList<long> categoryIds, CancellationToken ct)
    {
        var found = await categories.GetByIdsAsync(categoryIds, ct);
        var missing = categoryIds.Except(found.Select(c => c.Id)).ToList();
        if (missing.Count > 0)
        {
            throw ValidationFailures.For("CategoryIds", $"Unknown category id(s): {string.Join(", ", missing)}.");
        }

        return found;
    }

    private async Task EnsureShelfExistsAsync(long shelfId, CancellationToken ct)
    {
        if (await shelves.GetByIdAsync(shelfId, ct) is null)
        {
            throw ValidationFailures.For("ShelfId", $"Shelf {shelfId} does not exist.");
        }
    }
}
