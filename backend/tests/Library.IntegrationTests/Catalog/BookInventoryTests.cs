using System.Net;
using Library.Application.Catalog;
using Library.Domain.Catalog;
using Library.Domain.Identity;
using Library.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Library.IntegrationTests.Catalog;

[Collection(ApiCollection.Name)]
public class BookInventoryTests(ApiFixture fixture) : IAsyncLifetime
{
    private HttpClient _staff = null!;
    private CatalogBuilder _catalog = null!;

    public async Task InitializeAsync()
    {
        (_staff, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Librarian);
        _catalog = new CatalogBuilder(_staff);
    }

    public Task DisposeAsync()
    {
        _staff.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Staff_creates_a_book_with_copies_and_details_show_derived_availability()
    {
        var first = await _catalog.AuthorAsync("Terry", "Pratchett");
        var second = await _catalog.AuthorAsync("Neil", "Gaiman");
        var fantasy = await _catalog.CategoryAsync();

        var book = await _catalog.BookAsync(authors: [first, second], categories: [fantasy], copies: 2);

        book.Authors.Select(a => a.FullName).ShouldBe(["Terry Pratchett", "Neil Gaiman"]); // order preserved: primary first
        book.Categories.Single().Id.ShouldBe(fantasy.Id);
        book.TotalCopies.ShouldBe(2);
        book.AvailableCopies.ShouldBe(2);
        book.Availability.ShouldBe(BookAvailability.Available);
        book.Copies.ShouldAllBe(c => c.Status == CopyStatus.Available);
    }

    [Fact]
    public async Task Members_can_read_but_not_modify_inventory()
    {
        var book = await _catalog.BookAsync();
        var (member, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using (member)
        {
            (await member.GetAsync($"/api/v1/books/{book.Id}")).StatusCode.ShouldBe(HttpStatusCode.OK);
            (await member.DeleteAsync($"/api/v1/books/{book.Id}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await member.PostJsonAsync("/api/v1/categories", new { name = "Hack" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Fact]
    public async Task Invalid_isbn_and_unknown_references_return_400_with_field_errors()
    {
        var publisher = await _catalog.PublisherAsync();

        var response = await _staff.PostJsonAsync("/api/v1/books", new
        {
            isbn = "978-0-00-000000-0", title = "", publisherId = publisher.Id, publicationYear = 3000,
            authorIds = Array.Empty<long>(), categoryIds = Array.Empty<long>(),
        });
        using var body = await response.ReadJsonAsync();
        var errors = body.RootElement.GetProperty("errors");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        foreach (var field in new[] { "Isbn", "Title", "PublicationYear", "AuthorIds" })
        {
            errors.TryGetProperty(field, out _).ShouldBeTrue($"missing error for {field}");
        }

        var unknownAuthor = await _staff.PostJsonAsync("/api/v1/books", new
        {
            isbn = CatalogBuilder.NewIsbn(), title = "X", publisherId = publisher.Id, publicationYear = 2000,
            authorIds = new[] { 999_999L }, categoryIds = Array.Empty<long>(),
        });
        unknownAuthor.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await unknownAuthor.Content.ReadAsStringAsync()).ShouldContain("999999");
    }

    [Fact]
    public async Task Same_isbn_in_hyphenated_form_is_rejected_as_duplicate()
    {
        var book = await _catalog.BookAsync();
        var hyphenated = $"{book.Isbn[..3]}-{book.Isbn[3..5]}-{book.Isbn[5..]}";

        var response = await _staff.PostJsonAsync("/api/v1/books", new
        {
            isbn = hyphenated, title = "Duplicate", publisherId = book.Publisher.Id, publicationYear = 2000,
            authorIds = book.Authors.Select(a => a.Id).ToArray(), categoryIds = Array.Empty<long>(),
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).ShouldContain("ISBN already exists");
    }

    [Fact]
    public async Task Update_swaps_author_order_and_replaces_categories_in_one_request()
    {
        var a = await _catalog.AuthorAsync("Ann", "First");
        var b = await _catalog.AuthorAsync("Bob", "Second");
        var oldCategory = await _catalog.CategoryAsync();
        var newCategory = await _catalog.CategoryAsync();
        var book = await _catalog.BookAsync(authors: [a, b], categories: [oldCategory]);

        var updated = await (await _staff.PutJsonAsync($"/api/v1/books/{book.Id}", new
        {
            isbn = book.Isbn, title = book.Title + " (2nd ed.)", publisherId = book.Publisher.Id, publicationYear = 2001,
            description = (string?)null, authorIds = new[] { b.Id, a.Id }, categoryIds = new[] { newCategory.Id },
        })).ReadAsAsync<BookDetailsDto>();

        updated.Authors.Select(x => x.Id).ShouldBe([b.Id, a.Id]); // works thanks to the DEFERRABLE unique constraint
        updated.Categories.Select(c => c.Id).ShouldBe([newCategory.Id]);
        updated.Title.ShouldEndWith("(2nd ed.)");
    }

    [Fact]
    public async Task Copies_can_be_added_moved_and_marked_unavailable()
    {
        var book = await _catalog.BookAsync(copies: 1);
        var shelf = await _catalog.ShelfAsync();
        var copy = book.Copies.Single();

        var withTwo = await (await _staff.PostJsonAsync($"/api/v1/books/{book.Id}/copies", new { barcode = CatalogBuilder.NewBarcode(), shelfId = shelf.Id }))
            .ReadAsAsync<BookDetailsDto>();
        withTwo.TotalCopies.ShouldBe(2);

        var duplicate = await _staff.PostJsonAsync($"/api/v1/books/{book.Id}/copies", new { barcode = copy.Barcode, shelfId = shelf.Id });
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var afterMove = await (await _staff.PutJsonAsync($"/api/v1/copies/{copy.Id}", new { shelfId = shelf.Id, status = "Maintenance" }))
            .ReadAsAsync<BookDetailsDto>();
        var moved = afterMove.Copies.Single(c => c.Id == copy.Id);
        moved.ShelfCode.ShouldBe(shelf.Code);
        moved.Status.ShouldBe(CopyStatus.Maintenance);
        afterMove.AvailableCopies.ShouldBe(1);

        (await _staff.PutJsonAsync($"/api/v1/copies/{copy.Id}", new { shelfId = shelf.Id, status = "OnLoan" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest); // OnLoan only via borrowing
    }

    [Fact]
    public async Task Title_with_every_copy_unavailable_is_reported_unavailable()
    {
        var book = await _catalog.BookAsync(copies: 1);
        var copy = book.Copies.Single();

        var updated = await (await _staff.PutJsonAsync($"/api/v1/copies/{copy.Id}", new { shelfId = copy.ShelfId, status = "Lost" }))
            .ReadAsAsync<BookDetailsDto>();

        updated.AvailableCopies.ShouldBe(0);
        updated.Availability.ShouldBe(BookAvailability.Unavailable);
    }

    [Fact]
    public async Task Book_or_copy_on_loan_cannot_be_deleted_or_edited()
    {
        var book = await _catalog.BookAsync(copies: 1);
        var copy = book.Copies.Single();
        await using (var db = fixture.Database.CreateDbContext())
        {
            // Simulate a loan at the data level (borrowing itself is Phase 7).
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE book_copies SET status = 'OnLoan' WHERE id = {copy.Id}");
        }

        (await _staff.DeleteAsync($"/api/v1/books/{book.Id}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await _staff.DeleteAsync($"/api/v1/copies/{copy.Id}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await _staff.PutJsonAsync($"/api/v1/copies/{copy.Id}", new { shelfId = copy.ShelfId, status = "Lost" }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Deleting_a_book_is_a_soft_delete_and_the_isbn_can_be_catalogued_again()
    {
        var book = await _catalog.BookAsync(copies: 1);

        (await _staff.DeleteAsync($"/api/v1/books/{book.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _staff.GetAsync($"/api/v1/books/{book.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await using (var db = fixture.Database.CreateDbContext())
        {
            var row = await db.Books.IgnoreQueryFilters().SingleAsync(b => b.Id == book.Id);
            row.DeletedAt.ShouldNotBeNull();
            (await db.BookCopies.IgnoreQueryFilters().Where(c => c.BookId == book.Id).AllAsync(c => c.DeletedAt != null)).ShouldBeTrue();
        }

        var again = await _staff.PostJsonAsync("/api/v1/books", new
        {
            isbn = book.Isbn, title = book.Title, publisherId = book.Publisher.Id, publicationYear = 2000,
            authorIds = book.Authors.Select(a => a.Id).ToArray(), categoryIds = Array.Empty<long>(),
        });
        again.StatusCode.ShouldBe(HttpStatusCode.Created);
    }
}
