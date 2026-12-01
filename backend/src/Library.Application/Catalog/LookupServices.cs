using System.Text.RegularExpressions;
using FluentValidation;
using Library.Application.Common.Exceptions;
using Library.Application.Common.Interfaces;
using Library.Domain.Catalog;

namespace Library.Application.Catalog;

// Four small services with the same shape. Each stays explicit and readable (KISS) rather than hidden
// behind a generic "CRUD service" whose abstraction would cost more than the duplication it removes.

public interface IAuthorService
{
    Task<IReadOnlyList<AuthorDto>> ListAsync(CancellationToken ct);

    Task<AuthorDto> GetAsync(long id, CancellationToken ct);

    Task<AuthorDto> CreateAsync(SaveAuthorRequest request, CancellationToken ct);

    Task<AuthorDto> UpdateAsync(long id, SaveAuthorRequest request, CancellationToken ct);

    Task DeleteAsync(long id, CancellationToken ct);
}

public sealed class AuthorService(ILookupRepository<Author> repository, IUnitOfWork unitOfWork, IValidator<SaveAuthorRequest> validator) : IAuthorService
{
    public async Task<IReadOnlyList<AuthorDto>> ListAsync(CancellationToken ct) =>
        (await repository.ListAsync(ct)).OrderBy(a => a.LastName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(a => a.FirstName, StringComparer.OrdinalIgnoreCase).Select(AuthorDto.FromEntity).ToList();

    public async Task<AuthorDto> GetAsync(long id, CancellationToken ct) => AuthorDto.FromEntity(await FindAsync(id, ct));

    public async Task<AuthorDto> CreateAsync(SaveAuthorRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var author = new Author(request.FirstName, request.LastName);
        repository.Add(author);
        await unitOfWork.SaveChangesAsync(ct);
        return AuthorDto.FromEntity(author);
    }

    public async Task<AuthorDto> UpdateAsync(long id, SaveAuthorRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var author = await FindAsync(id, ct);
        author.Rename(request.FirstName, request.LastName);
        await unitOfWork.SaveChangesAsync(ct);
        return AuthorDto.FromEntity(author);
    }

    public async Task DeleteAsync(long id, CancellationToken ct)
    {
        repository.Remove(await FindAsync(id, ct));
        await unitOfWork.SaveChangesAsync(ct); // FK RESTRICT → 409 "still in use" when books reference the author
    }

    private async Task<Author> FindAsync(long id, CancellationToken ct) =>
        await repository.GetByIdAsync(id, ct) ?? throw new NotFoundException("Author", id);
}

public interface IPublisherService
{
    Task<IReadOnlyList<PublisherDto>> ListAsync(CancellationToken ct);

    Task<PublisherDto> GetAsync(long id, CancellationToken ct);

    Task<PublisherDto> CreateAsync(SavePublisherRequest request, CancellationToken ct);

    Task<PublisherDto> UpdateAsync(long id, SavePublisherRequest request, CancellationToken ct);

    Task DeleteAsync(long id, CancellationToken ct);
}

public sealed class PublisherService(ILookupRepository<Publisher> repository, IUnitOfWork unitOfWork, IValidator<SavePublisherRequest> validator) : IPublisherService
{
    public async Task<IReadOnlyList<PublisherDto>> ListAsync(CancellationToken ct) =>
        (await repository.ListAsync(ct)).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Select(PublisherDto.FromEntity).ToList();

    public async Task<PublisherDto> GetAsync(long id, CancellationToken ct) => PublisherDto.FromEntity(await FindAsync(id, ct));

    public async Task<PublisherDto> CreateAsync(SavePublisherRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var publisher = new Publisher(request.Name);
        repository.Add(publisher);
        await unitOfWork.SaveChangesAsync(ct);
        return PublisherDto.FromEntity(publisher);
    }

    public async Task<PublisherDto> UpdateAsync(long id, SavePublisherRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var publisher = await FindAsync(id, ct);
        publisher.Rename(request.Name);
        await unitOfWork.SaveChangesAsync(ct);
        return PublisherDto.FromEntity(publisher);
    }

    public async Task DeleteAsync(long id, CancellationToken ct)
    {
        repository.Remove(await FindAsync(id, ct));
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task<Publisher> FindAsync(long id, CancellationToken ct) =>
        await repository.GetByIdAsync(id, ct) ?? throw new NotFoundException("Publisher", id);
}

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> ListAsync(CancellationToken ct);

    Task<CategoryDto> GetAsync(long id, CancellationToken ct);

    Task<CategoryDto> CreateAsync(SaveCategoryRequest request, CancellationToken ct);

    Task<CategoryDto> UpdateAsync(long id, SaveCategoryRequest request, CancellationToken ct);

    Task DeleteAsync(long id, CancellationToken ct);
}

public sealed partial class CategoryService(ILookupRepository<Category> repository, IUnitOfWork unitOfWork, IValidator<SaveCategoryRequest> validator) : ICategoryService
{
    public async Task<IReadOnlyList<CategoryDto>> ListAsync(CancellationToken ct) =>
        (await repository.ListAsync(ct)).OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Select(CategoryDto.FromEntity).ToList();

    public async Task<CategoryDto> GetAsync(long id, CancellationToken ct) => CategoryDto.FromEntity(await FindAsync(id, ct));

    public async Task<CategoryDto> CreateAsync(SaveCategoryRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var category = new Category(request.Name, SlugFor(request));
        repository.Add(category);
        await unitOfWork.SaveChangesAsync(ct);
        return CategoryDto.FromEntity(category);
    }

    public async Task<CategoryDto> UpdateAsync(long id, SaveCategoryRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var category = await FindAsync(id, ct);
        category.Update(request.Name, SlugFor(request));
        await unitOfWork.SaveChangesAsync(ct);
        return CategoryDto.FromEntity(category);
    }

    public async Task DeleteAsync(long id, CancellationToken ct)
    {
        repository.Remove(await FindAsync(id, ct));
        await unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>"Science Fiction &amp; Fantasy!" → "science-fiction-fantasy".</summary>
    public static string Slugify(string name) =>
        NonAlphanumeric().Replace(name.Trim().ToLowerInvariant(), "-").Trim('-');

    private static string SlugFor(SaveCategoryRequest request) =>
        string.IsNullOrWhiteSpace(request.Slug) ? Slugify(request.Name) : request.Slug.Trim();

    private async Task<Category> FindAsync(long id, CancellationToken ct) =>
        await repository.GetByIdAsync(id, ct) ?? throw new NotFoundException("Category", id);

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphanumeric();
}

public interface IShelfService
{
    Task<IReadOnlyList<ShelfDto>> ListAsync(CancellationToken ct);

    Task<ShelfDto> GetAsync(long id, CancellationToken ct);

    Task<ShelfDto> CreateAsync(SaveShelfRequest request, CancellationToken ct);

    Task<ShelfDto> UpdateAsync(long id, SaveShelfRequest request, CancellationToken ct);

    Task DeleteAsync(long id, CancellationToken ct);
}

public sealed class ShelfService(ILookupRepository<Shelf> repository, IUnitOfWork unitOfWork, IValidator<SaveShelfRequest> validator) : IShelfService
{
    public async Task<IReadOnlyList<ShelfDto>> ListAsync(CancellationToken ct) =>
        (await repository.ListAsync(ct)).OrderBy(s => s.Code, StringComparer.Ordinal).Select(ShelfDto.FromEntity).ToList();

    public async Task<ShelfDto> GetAsync(long id, CancellationToken ct) => ShelfDto.FromEntity(await FindAsync(id, ct));

    public async Task<ShelfDto> CreateAsync(SaveShelfRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var shelf = new Shelf(request.Code, request.Name, request.Floor, request.Section);
        repository.Add(shelf);
        await unitOfWork.SaveChangesAsync(ct);
        return ShelfDto.FromEntity(shelf);
    }

    public async Task<ShelfDto> UpdateAsync(long id, SaveShelfRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var shelf = await FindAsync(id, ct);
        shelf.Update(request.Code, request.Name, request.Floor, request.Section);
        await unitOfWork.SaveChangesAsync(ct);
        return ShelfDto.FromEntity(shelf);
    }

    public async Task DeleteAsync(long id, CancellationToken ct)
    {
        repository.Remove(await FindAsync(id, ct));
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task<Shelf> FindAsync(long id, CancellationToken ct) =>
        await repository.GetByIdAsync(id, ct) ?? throw new NotFoundException("Shelf", id);
}
