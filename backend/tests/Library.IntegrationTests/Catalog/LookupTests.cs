using System.Net;
using Library.Application.Catalog;
using Library.Domain.Identity;
using Library.IntegrationTests.Infrastructure;

namespace Library.IntegrationTests.Catalog;

[Collection(ApiCollection.Name)]
public class LookupTests(ApiFixture fixture) : IAsyncLifetime
{
    private HttpClient _staff = null!;
    private CatalogBuilder _catalog = null!;

    public async Task InitializeAsync()
    {
        (_staff, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Admin);
        _catalog = new CatalogBuilder(_staff);
    }

    public Task DisposeAsync()
    {
        _staff.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Category_slug_is_generated_and_names_are_unique_case_insensitively()
    {
        var name = CatalogBuilder.Unique("Science Fiction & Fantasy");
        var category = await _catalog.CategoryAsync(name);

        category.Slug.ShouldStartWith("science-fiction-fantasy-");
        (await _staff.PostJsonAsync("/api/v1/categories", new { name = name.ToUpperInvariant(), slug = "other-slug" }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Lookup_in_use_cannot_be_deleted_but_unused_one_can()
    {
        var used = await _catalog.CategoryAsync();
        var unused = await _catalog.CategoryAsync();
        await _catalog.BookAsync(categories: [used]);

        var blocked = await _staff.DeleteAsync($"/api/v1/categories/{used.Id}");
        blocked.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await blocked.Content.ReadAsStringAsync()).ShouldContain("still in use");

        (await _staff.DeleteAsync($"/api/v1/categories/{unused.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _staff.GetAsync($"/api/v1/categories/{unused.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Author_and_shelf_can_be_updated_and_listed()
    {
        var author = await _catalog.AuthorAsync(null, CatalogBuilder.Unique("Homer"));
        author.FullName.ShouldBe(author.LastName); // single-name author

        var renamed = await (await _staff.PutJsonAsync($"/api/v1/authors/{author.Id}", new { firstName = "Ursula K.", lastName = "Le Guin" }))
            .ReadAsAsync<AuthorDto>();
        renamed.FullName.ShouldBe("Ursula K. Le Guin");

        var shelf = await _catalog.ShelfAsync();
        var updatedShelf = await (await _staff.PutJsonAsync($"/api/v1/shelves/{shelf.Id}", new { code = shelf.Code, name = "Renamed", floor = "2", section = "Rare" }))
            .ReadAsAsync<ShelfDto>();
        updatedShelf.Name.ShouldBe("Renamed");

        var shelves = await (await _staff.GetAsync("/api/v1/shelves")).ReadAsAsync<List<ShelfDto>>();
        shelves.ShouldContain(s => s.Id == shelf.Id);
    }
}
