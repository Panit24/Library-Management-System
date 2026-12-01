using System.Net;
using Library.Application.Catalog;
using Library.Application.Identity;
using Library.Domain.Identity;
using Library.IntegrationTests.Infrastructure;

namespace Library.IntegrationTests.Catalog;

/// <summary>Remaining CRUD paths of the reference-data and user endpoints.</summary>
[Collection(ApiCollection.Name)]
public class LookupCrudTests(ApiFixture fixture) : IAsyncLifetime
{
    private HttpClient _admin = null!;
    private CatalogBuilder _catalog = null!;

    public async Task InitializeAsync()
    {
        (_admin, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Admin);
        _catalog = new CatalogBuilder(_admin);
    }

    public Task DisposeAsync()
    {
        _admin.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Publisher_full_lifecycle()
    {
        var publisher = await _catalog.PublisherAsync();

        var renamed = await (await _admin.PutJsonAsync($"/api/v1/publishers/{publisher.Id}", new { name = publisher.Name + " Ltd" })).ReadAsAsync<PublisherDto>();
        renamed.Name.ShouldEndWith(" Ltd");
        (await (await _admin.GetAsync($"/api/v1/publishers/{publisher.Id}")).ReadAsAsync<PublisherDto>()).Name.ShouldBe(renamed.Name);
        (await (await _admin.GetAsync("/api/v1/publishers")).ReadAsAsync<List<PublisherDto>>()).ShouldContain(p => p.Id == publisher.Id);

        (await _admin.DeleteAsync($"/api/v1/publishers/{publisher.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _admin.GetAsync($"/api/v1/publishers/{publisher.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Author_used_by_a_book_cannot_be_deleted_but_category_can_be_renamed()
    {
        var author = await _catalog.AuthorAsync("Used", CatalogBuilder.Unique("Author"));
        await _catalog.BookAsync(authors: [author]);

        (await _admin.DeleteAsync($"/api/v1/authors/{author.Id}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await (await _admin.GetAsync($"/api/v1/authors/{author.Id}")).ReadAsAsync<AuthorDto>()).Id.ShouldBe(author.Id);
        (await (await _admin.GetAsync("/api/v1/authors")).ReadAsAsync<List<AuthorDto>>()).ShouldContain(a => a.Id == author.Id);

        var category = await _catalog.CategoryAsync();
        var renamed = await (await _admin.PutJsonAsync($"/api/v1/categories/{category.Id}", new { name = category.Name + " II", slug = (string?)null }))
            .ReadAsAsync<CategoryDto>();
        renamed.Slug.ShouldEndWith("-ii");
        (await _admin.PutJsonAsync($"/api/v1/categories/{category.Id}", new { name = "X", slug = "Not A Slug!" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Shelf_delete_and_unknown_ids_return_404()
    {
        var shelf = await _catalog.ShelfAsync();
        (await _admin.DeleteAsync($"/api/v1/shelves/{shelf.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        foreach (var url in new[] { "/api/v1/shelves/999999", "/api/v1/authors/999999", "/api/v1/categories/999999", "/api/v1/books/999999", "/api/v1/users/999999" })
        {
            (await _admin.GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.NotFound, url);
        }

        (await _admin.PutJsonAsync("/api/v1/shelves/999999", new { code = "X", name = "Y" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Staff_can_read_a_single_user_and_admin_can_promote_a_member()
    {
        var member = await fixture.CreateUserAsync(RoleNames.Member);

        (await (await _admin.GetAsync($"/api/v1/users/{member.Id}")).ReadAsAsync<UserDto>()).Email.ShouldBe(member.Email);
        var promoted = await (await _admin.PatchJsonAsync($"/api/v1/users/{member.Id}", new { role = "Librarian" })).ReadAsAsync<UserDto>();

        promoted.Role.ShouldBe(RoleNames.Librarian);
        (await _admin.PatchJsonAsync($"/api/v1/users/{member.Id}", new { })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
