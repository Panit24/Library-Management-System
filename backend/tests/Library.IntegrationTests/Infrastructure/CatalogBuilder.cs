using Library.Application.Catalog;

namespace Library.IntegrationTests.Infrastructure;

/// <summary>Creates catalog data THROUGH THE API (so tests also exercise the endpoints), with unique names.</summary>
public sealed class CatalogBuilder(HttpClient staffClient)
{
    private static int _barcodeSequence;

    public static string Unique(string prefix) => $"{prefix} {Guid.NewGuid().ToString("N")[..8]}";

    public static string NewBarcode() => $"T-{Interlocked.Increment(ref _barcodeSequence):D5}-{Guid.NewGuid().ToString("N")[..6]}";

    /// <summary>A random but VALID ISBN-13 (979 prefix + correct check digit).</summary>
    public static string NewIsbn()
    {
        var digits = "979" + string.Concat(Enumerable.Range(0, 9).Select(_ => Random.Shared.Next(10)));
        var sum = digits.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum();
        return digits + ((10 - (sum % 10)) % 10);
    }

    public async Task<PublisherDto> PublisherAsync(string? name = null) =>
        await (await staffClient.PostJsonAsync("/api/v1/publishers", new { name = name ?? Unique("Publisher") })).ReadAsAsync<PublisherDto>();

    public async Task<AuthorDto> AuthorAsync(string? firstName, string lastName) =>
        await (await staffClient.PostJsonAsync("/api/v1/authors", new { firstName, lastName })).ReadAsAsync<AuthorDto>();

    public async Task<CategoryDto> CategoryAsync(string? name = null) =>
        await (await staffClient.PostJsonAsync("/api/v1/categories", new { name = name ?? Unique("Category") })).ReadAsAsync<CategoryDto>();

    public async Task<ShelfDto> ShelfAsync() =>
        await (await staffClient.PostJsonAsync("/api/v1/shelves", new { code = Unique("S").Replace(" ", "-", StringComparison.Ordinal), name = "Test shelf", floor = "1", section = "Test" })).ReadAsAsync<ShelfDto>();

    public async Task<BookDetailsDto> BookAsync(
        string? title = null,
        IReadOnlyList<AuthorDto>? authors = null,
        IReadOnlyList<CategoryDto>? categories = null,
        int copies = 1,
        int year = 2000,
        PublisherDto? publisher = null)
    {
        publisher ??= await PublisherAsync();
        authors ??= [await AuthorAsync("Test", Unique("Author"))];
        var shelf = await ShelfAsync();
        var request = new
        {
            isbn = NewIsbn(),
            title = title ?? Unique("Book"),
            publisherId = publisher.Id,
            publicationYear = year,
            description = "Created by an integration test.",
            authorIds = authors.Select(a => a.Id).ToArray(),
            categoryIds = (categories ?? []).Select(c => c.Id).ToArray(),
            copies = Enumerable.Range(0, copies).Select(_ => new { barcode = NewBarcode(), shelfId = shelf.Id }).ToArray(),
        };
        return await (await staffClient.PostJsonAsync("/api/v1/books", request)).ReadAsAsync<BookDetailsDto>();
    }
}
