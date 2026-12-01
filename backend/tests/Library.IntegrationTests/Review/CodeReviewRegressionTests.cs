using System.Net;
using Library.Application.Catalog;
using Library.Application.Common.Models;
using Library.Domain.Catalog;
using Library.Domain.Circulation;
using Library.Domain.Identity;
using Library.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace Library.IntegrationTests.Review;

/// <summary>Regression tests for the issues found by the Phase 12 independent code review.</summary>
[Collection(ApiCollection.Name)]
public class CodeReviewRegressionTests(ApiFixture fixture)
{
    /// <summary>
    /// Finding #1: a librarian changing a copy's status while a member borrows it must never leave an
    /// Active loan on a copy that isn't OnLoan (which made the loan impossible to return).
    /// </summary>
    [Fact]
    public async Task Concurrent_copy_edit_and_borrow_never_leave_an_inconsistent_loan()
    {
        var (librarian, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Librarian);
        using var _ = librarian;
        var catalog = new CatalogBuilder(librarian);

        for (var round = 0; round < 8; round++)
        {
            var book = await catalog.BookAsync(copies: 1);
            var copy = book.Copies[0];
            var (member, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
            using (member)
            {
                using var start = new ManualResetEventSlim(false);
                var borrow = Task.Run(async () => { start.Wait(); return await member.PostJsonAsync("/api/v1/loans/borrow", new { bookId = book.Id }); });
                var edit = Task.Run(async () => { start.Wait(); return await librarian.PutJsonAsync($"/api/v1/copies/{copy.Id}", new { shelfId = copy.ShelfId, status = "Maintenance" }); });
                start.Set();
                await Task.WhenAll(borrow, edit);
            }

            await using var db = fixture.Database.CreateDbContext();
            var status = await db.BookCopies.Where(c => c.Id == copy.Id).Select(c => c.Status).SingleAsync();
            var activeLoans = await db.Loans.CountAsync(l => l.CopyId == copy.Id && l.Status == LoanStatus.Active);

            // Exactly one of the two operations won, and the data agrees with itself.
            (activeLoans == 1 ? status == CopyStatus.OnLoan : status == CopyStatus.Maintenance)
                .ShouldBeTrue($"round {round}: {activeLoans} active loan(s) but copy status {status}");
        }
    }

    /// <summary>Finding #4: deactivation and role changes take effect immediately, not when the token expires.</summary>
    [Fact]
    public async Task Existing_token_stops_working_when_account_is_deactivated_or_demoted()
    {
        var (admin, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Admin);
        var (librarian, librarianUser) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Librarian);
        var (member, memberUser) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using (admin)
        using (librarian)
        using (member)
        {
            (await librarian.GetAsync("/api/v1/users")).StatusCode.ShouldBe(HttpStatusCode.OK);

            (await admin.PatchJsonAsync($"/api/v1/users/{librarianUser.Id}", new { role = "Member" })).EnsureSuccessStatusCode();
            (await librarian.GetAsync("/api/v1/users")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized); // old "Librarian" token rejected

            (await admin.PatchJsonAsync($"/api/v1/users/{memberUser.Id}", new { isActive = false })).EnsureSuccessStatusCode();
            (await member.GetAsync("/api/v1/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }
    }

    /// <summary>Finding #5: a query that normalizes to an empty ISBN ("-") must not match every book.</summary>
    [Theory]
    [InlineData("q=-")]
    [InlineData("q=%20-%20")]
    [InlineData("isbn=-")]
    public async Task Separator_only_search_does_not_return_the_whole_catalog(string query)
    {
        var (librarian, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Librarian);
        using (librarian)
        {
            await new CatalogBuilder(librarian).BookAsync(title: "Plain Title Without Dash");

            var page = await (await librarian.GetAsync($"/api/v1/books?{query}")).ReadAsAsync<PagedResult<BookSummaryDto>>();

            page.Items.ShouldNotContain(b => b.Title == "Plain Title Without Dash");
        }
    }

    /// <summary>Finding #3: the placeholder JWT key from .env.example must be refused at start-up.</summary>
    [Fact]
    public void Placeholder_signing_key_prevents_startup()
    {
        using var factory = new LibraryApiFactory(fixture.Database.ConnectionString)
            .WithWebHostBuilder(b => b.UseSetting("Jwt:SigningKey", "change-me-to-a-long-random-secret-of-at-least-32-characters"));

        var error = Should.Throw<OptionsValidationException>(() => factory.CreateClient());

        error.Message.ShouldContain("placeholder");
    }
}
