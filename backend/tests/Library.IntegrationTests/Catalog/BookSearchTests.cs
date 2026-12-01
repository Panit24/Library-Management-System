using System.Net;
using Library.Application.Catalog;
using Library.Application.Common.Models;
using Library.Domain.Identity;
using Library.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Library.IntegrationTests.Catalog;

/// <summary>
/// Search / filter / sort / paging against a fixed dataset. Every title carries a unique marker word and
/// every query includes it, so data created by other tests never interferes.
/// <code>
///  Title        Primary author        Categories          Copies
///  Dune         Frank Herbert         SciFi               Available
///  Dragonflight Anne McCaffrey        SciFi, Fantasy      Maintenance
///  Hobbit       J.R.R. Tolkien        Fantasy, Children   Available, OnLoan
///  earthsea     Ursula K. Le Guin     Fantasy, Children   Lost           (lower-case on purpose: collation test)
///  Odyssey      Homer (single name)   -                   Available
/// </code>
/// </summary>
[Collection(ApiCollection.Name)]
public class BookSearchTests(ApiFixture fixture) : IAsyncLifetime
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static Dataset? _data;

    private HttpClient _member = null!;

    private Dataset Data => _data!;

    public async Task InitializeAsync()
    {
        await Gate.WaitAsync();
        try
        {
            _data ??= await CreateDatasetAsync();
        }
        finally
        {
            Gate.Release();
        }

        (_member, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member); // searching is a member capability
    }

    public Task DisposeAsync()
    {
        _member.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Free_text_marker_returns_the_whole_dataset()
    {
        var page = await SearchAsync("");
        page.TotalCount.ShouldBe(5);
    }

    [Fact]
    public async Task Categories_all_is_AND() =>
        Titles(await SearchAsync($"&categoriesAll={Data.SciFi}&categoriesAll={Data.Fantasy}")).ShouldBe(["Dragonflight"]);

    [Fact]
    public async Task Categories_any_is_OR() =>
        Titles(await SearchAsync($"&categoriesAny={Data.SciFi}&categoriesAny={Data.Children}"))
            .ShouldBe(["Dragonflight", "Dune", "earthsea", "Hobbit"]);

    [Fact]
    public async Task Categories_exclude_is_NOT() =>
        Titles(await SearchAsync($"&categoriesAny={Data.Fantasy}&categoriesExclude={Data.Children}")).ShouldBe(["Dragonflight"]);

    [Fact]
    public async Task Single_status_filter_matches_titles_with_a_copy_in_that_status() =>
        Titles(await SearchAsync("&statuses=Available")).ShouldBe(["Dune", "Hobbit", "Odyssey"]);

    [Fact]
    public async Task Multiple_statuses_are_OR() =>
        Titles(await SearchAsync("&statuses=OnLoan&statuses=Maintenance")).ShouldBe(["Dragonflight", "Hobbit"]);

    [Fact]
    public async Task Different_filter_groups_are_combined_with_AND() =>
        Titles(await SearchAsync($"&categoriesAny={Data.Fantasy}&statuses=Available")).ShouldBe(["Hobbit"]);

    [Theory]
    [InlineData("&author=tolk", "Hobbit")]              // partial last name
    [InlineData("&author=FRANK%20HERBERT", "Dune")]     // full name, case-insensitive
    [InlineData("&author=homer", "Odyssey")]           // single-name author
    [InlineData("&title=dragon", "Dragonflight")]
    public async Task Field_specific_search(string query, string expected) =>
        Titles(await SearchAsync(query)).ShouldBe([expected]);

    [Fact]
    public async Task Isbn_search_ignores_hyphens_and_matches_partially()
    {
        var isbn = Data.DuneIsbn;
        var partialHyphenated = $"{isbn[3..6]}-{isbn[6..10]}";

        Titles(await SearchAsync($"&isbn={partialHyphenated}")).ShouldBe(["Dune"]);
    }

    [Fact]
    public async Task Sort_by_title_is_alphabetical_and_case_insensitive()
    {
        Titles(await SearchAsync("&sort=title_asc"), keepOrder: true).ShouldBe(["Dragonflight", "Dune", "earthsea", "Hobbit", "Odyssey"]);
        Titles(await SearchAsync("&sort=title_desc"), keepOrder: true).ShouldBe(["Odyssey", "Hobbit", "earthsea", "Dune", "Dragonflight"]);
    }

    [Fact]
    public async Task Sort_by_author_last_name()
    {
        Titles(await SearchAsync("&sort=author_last_asc"), keepOrder: true).ShouldBe(["Dune", "Odyssey", "earthsea", "Dragonflight", "Hobbit"]); // Herbert, Homer, Le Guin, McCaffrey, Tolkien
        Titles(await SearchAsync("&sort=author_last_desc"), keepOrder: true).ShouldBe(["Hobbit", "Dragonflight", "earthsea", "Odyssey", "Dune"]);
    }

    [Fact]
    public async Task Sort_by_author_full_name()
    {
        // Anne McCaffrey, Frank Herbert, Homer, J.R.R. Tolkien, Ursula K. Le Guin
        Titles(await SearchAsync("&sort=author_full_asc"), keepOrder: true).ShouldBe(["Dragonflight", "Dune", "Odyssey", "Hobbit", "earthsea"]);
        Titles(await SearchAsync("&sort=author_full_desc"), keepOrder: true).ShouldBe(["earthsea", "Hobbit", "Odyssey", "Dune", "Dragonflight"]);
    }

    [Fact]
    public async Task Pagination_returns_disjoint_pages_with_correct_metadata()
    {
        var pages = new List<PagedResult<BookSummaryDto>>();
        for (var page = 1; page <= 3; page++)
        {
            pages.Add(await SearchAsync($"&sort=title_asc&pageSize=2&page={page}"));
        }

        pages.Select(p => p.Items.Count).ShouldBe([2, 2, 1]);
        pages.ShouldAllBe(p => p.TotalCount == 5 && p.TotalPages == 3);
        pages.SelectMany(p => p.Items).Select(b => b.Id).Distinct().Count().ShouldBe(5);
        pages[0].HasPreviousPage.ShouldBeFalse();
        pages[2].HasNextPage.ShouldBeFalse();
    }

    [Fact]
    public async Task Summary_contains_authors_categories_and_availability_counts()
    {
        var hobbit = (await SearchAsync("&title=hobbit")).Items.Single();

        hobbit.Authors.ShouldBe(["J.R.R. Tolkien"]);
        hobbit.Categories.Count.ShouldBe(2);
        hobbit.TotalCopies.ShouldBe(2);
        hobbit.AvailableCopies.ShouldBe(1);
        hobbit.Availability.ShouldBe(BookAvailability.Available);
    }

    [Theory]
    [InlineData("'; DROP TABLE books; --")]
    [InlineData("%")]
    [InlineData("_")]
    public async Task Malicious_or_wildcard_input_is_treated_as_literal_text(string input)
    {
        var response = await _member.GetAsync($"/api/v1/books?q={Uri.EscapeDataString(input)}");
        var page = await response.ReadAsAsync<PagedResult<BookSummaryDto>>();

        page.TotalCount.ShouldBe(0); // no title contains these characters; "%" did NOT act as "match everything"
        (await SearchAsync("")).TotalCount.ShouldBe(5); // and the table is obviously still there
    }

    [Theory]
    [InlineData("sort=popularity")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("page=0")]
    [InlineData("statuses=Borrowed")]
    public async Task Invalid_search_parameters_return_400(string query) =>
        (await _member.GetAsync($"/api/v1/books?{query}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Including_and_excluding_the_same_category_returns_400() =>
        (await _member.GetAsync($"/api/v1/books?categoriesAny={Data.SciFi}&categoriesExclude={Data.SciFi}"))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

    private async Task<PagedResult<BookSummaryDto>> SearchAsync(string extraQuery)
    {
        // A repeated query key binds its FIRST value, so only add the default page size when the test sets none.
        var pageSize = extraQuery.Contains("pageSize=", StringComparison.Ordinal) ? string.Empty : "&pageSize=50";
        return await (await _member.GetAsync($"/api/v1/books?q={Data.Marker}{pageSize}{extraQuery}")).ReadAsAsync<PagedResult<BookSummaryDto>>();
    }

    private List<string> Titles(PagedResult<BookSummaryDto> page, bool keepOrder = false)
    {
        var titles = page.Items.Select(b => b.Title.Replace(Data.Marker + " ", string.Empty, StringComparison.Ordinal)).ToList();
        return keepOrder ? titles : titles.Order(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private sealed record Dataset(string Marker, long SciFi, long Fantasy, long Children, string DuneIsbn);

    private async Task<Dataset> CreateDatasetAsync()
    {
        var (staff, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Librarian);
        using (staff)
        {
            var catalog = new CatalogBuilder(staff);
            var marker = "zq" + Guid.NewGuid().ToString("N")[..8];
            var scifi = await catalog.CategoryAsync();
            var fantasy = await catalog.CategoryAsync();
            var children = await catalog.CategoryAsync();

            var dune = await catalog.BookAsync($"{marker} Dune", [await catalog.AuthorAsync("Frank", "Herbert")], [scifi]);
            var dragonflight = await catalog.BookAsync($"{marker} Dragonflight", [await catalog.AuthorAsync("Anne", "McCaffrey")], [scifi, fantasy]);
            var hobbit = await catalog.BookAsync($"{marker} Hobbit", [await catalog.AuthorAsync("J.R.R.", "Tolkien")], [fantasy, children], copies: 2);
            var earthsea = await catalog.BookAsync($"{marker} earthsea", [await catalog.AuthorAsync("Ursula K.", "Le Guin")], [fantasy, children]);
            await catalog.BookAsync($"{marker} Odyssey", [await catalog.AuthorAsync(null, "Homer")]);

            await using var db = fixture.Database.CreateDbContext();
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE book_copies SET status = 'Maintenance' WHERE book_id = {dragonflight.Id}");
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE book_copies SET status = 'Lost' WHERE book_id = {earthsea.Id}");
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE book_copies SET status = 'OnLoan' WHERE id = {hobbit.Copies[0].Id}");

            return new Dataset(marker, scifi.Id, fantasy.Id, children.Id, dune.Isbn);
        }
    }
}
