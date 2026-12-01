using System.Net;
using Library.Application.Catalog;
using Library.Application.Circulation;
using Library.Application.Common.Models;
using Library.Domain.Identity;
using Library.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Library.IntegrationTests.Circulation;

[Collection(ApiCollection.Name)]
public class TransactionHistoryTests(ApiFixture fixture) : IAsyncLifetime
{
    private HttpClient _librarian = null!;
    private CatalogBuilder _catalog = null!;

    public async Task InitializeAsync()
    {
        (_librarian, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Librarian);
        _catalog = new CatalogBuilder(_librarian);
    }

    public Task DisposeAsync()
    {
        _librarian.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task History_entry_contains_user_book_dates_and_status()
    {
        var (member, user) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using (member)
        {
            var book = await _catalog.BookAsync();
            var loan = await BorrowAsync(member, book);
            await (await member.PostAsync($"/api/v1/loans/{loan.Id}/return", null)).ReadAsAsync<LoanDto>();

            var entry = (await StaffHistoryAsync($"userId={user.Id}")).Items.Single(l => l.Id == loan.Id);

            entry.BorrowerEmail.ShouldBe(user.Email);
            entry.BorrowerName.ShouldBe($"Test {RoleNames.Member}");
            entry.BookTitle.ShouldBe(book.Title);
            entry.BookIsbn.ShouldBe(book.Isbn);
            entry.CopyBarcode.ShouldBe(book.Copies[0].Barcode);
            entry.BorrowedAt.ShouldBeLessThanOrEqualTo(entry.ReturnedAt!.Value);
            entry.Status.ShouldBe(LoanDisplayStatus.Returned);
        }
    }

    [Fact]
    public async Task Personal_history_shows_only_the_callers_loans_even_if_another_user_id_is_passed()
    {
        var (alice, aliceUser) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        var (bob, bobUser) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using (alice)
        using (bob)
        {
            await BorrowAsync(alice, await _catalog.BookAsync());
            await BorrowAsync(bob, await _catalog.BookAsync());

            var page = await (await alice.GetAsync($"/api/v1/loans/me?userId={bobUser.Id}")).ReadAsAsync<PagedResult<LoanDto>>();

            page.TotalCount.ShouldBe(1);
            page.Items.ShouldAllBe(l => l.BorrowerId == aliceUser.Id);
        }
    }

    [Fact]
    public async Task Members_cannot_read_the_complete_history()
    {
        var (member, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using (member)
        {
            (await member.GetAsync("/api/v1/loans")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Fact]
    public async Task Status_filter_distinguishes_active_overdue_and_returned()
    {
        var (member, user) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using (member)
        {
            var active = await BorrowAsync(member, await _catalog.BookAsync());
            var overdue = await BorrowAsync(member, await _catalog.BookAsync());
            var returned = await BorrowAsync(member, await _catalog.BookAsync());
            await (await member.PostAsync($"/api/v1/loans/{returned.Id}/return", null)).ReadAsAsync<LoanDto>();
            await MakeOverdueAsync(overdue.Id);

            (await MyLoansAsync(member, "status=Active")).Items.Select(l => l.Id).ShouldBe([active.Id]);
            (await MyLoansAsync(member, "status=Overdue")).Items.Select(l => l.Id).ShouldBe([overdue.Id]);
            (await MyLoansAsync(member, "status=Returned")).Items.Select(l => l.Id).ShouldBe([returned.Id]);
            (await StaffHistoryAsync($"userId={user.Id}&status=Overdue")).Items.Single().Status.ShouldBe(LoanDisplayStatus.Overdue);
        }
    }

    [Fact]
    public async Task Staff_can_filter_by_book_text_and_date_range_and_sort_oldest_first()
    {
        var book = await _catalog.BookAsync(copies: 2);
        var (m1, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        var (m2, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using (m1)
        using (m2)
        {
            var first = await BorrowAsync(m1, book);
            var second = await BorrowAsync(m2, book);

            var byBook = await StaffHistoryAsync($"bookId={book.Id}&sort=oldest");
            byBook.Items.Select(l => l.Id).ShouldBe([first.Id, second.Id]);

            var byBarcode = await StaffHistoryAsync($"q={Uri.EscapeDataString(second.CopyBarcode)}");
            byBarcode.Items.Select(l => l.Id).ShouldBe([second.Id]);

            var future = DateTimeOffset.UtcNow.AddDays(1).ToString("O");
            (await StaffHistoryAsync($"bookId={book.Id}&from={Uri.EscapeDataString(future)}")).TotalCount.ShouldBe(0);
        }
    }

    [Fact]
    public async Task History_is_paged_newest_first()
    {
        var (member, user) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using (member)
        {
            for (var i = 0; i < 3; i++)
            {
                var loan = await BorrowAsync(member, await _catalog.BookAsync());
                await (await member.PostAsync($"/api/v1/loans/{loan.Id}/return", null)).ReadAsAsync<LoanDto>();
            }

            var page1 = await StaffHistoryAsync($"userId={user.Id}&pageSize=2&page=1");
            var page2 = await StaffHistoryAsync($"userId={user.Id}&pageSize=2&page=2");

            page1.TotalCount.ShouldBe(3);
            page1.Items.Count.ShouldBe(2);
            page2.Items.Count.ShouldBe(1);
            page1.Items[0].BorrowedAt.ShouldBeGreaterThanOrEqualTo(page1.Items[1].BorrowedAt);
        }
    }

    [Fact]
    public async Task History_keeps_loans_of_books_that_were_later_deleted()
    {
        var (member, user) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using (member)
        {
            var book = await _catalog.BookAsync();
            var loan = await BorrowAsync(member, book);
            await (await member.PostAsync($"/api/v1/loans/{loan.Id}/return", null)).ReadAsAsync<LoanDto>();
            (await _librarian.DeleteAsync($"/api/v1/books/{book.Id}")).EnsureSuccessStatusCode();

            var entry = (await StaffHistoryAsync($"userId={user.Id}")).Items.Single();
            entry.BookTitle.ShouldBe(book.Title);
        }
    }

    [Fact]
    public async Task Invalid_history_filters_return_400()
    {
        (await _librarian.GetAsync("/api/v1/loans?status=Lost")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _librarian.GetAsync("/api/v1/loans?sort=random")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _librarian.GetAsync("/api/v1/loans?from=2026-02-01T00:00:00Z&to=2026-01-01T00:00:00Z")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Member_dashboard_counts_their_loans()
    {
        var (member, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using (member)
        {
            await BorrowAsync(member, await _catalog.BookAsync());
            var overdue = await BorrowAsync(member, await _catalog.BookAsync());
            await MakeOverdueAsync(overdue.Id);

            var summary = await (await member.GetAsync("/api/v1/dashboard/summary")).ReadAsAsync<DashboardSummaryDto>();

            summary.Role.ShouldBe(RoleNames.Member);
            summary.Staff.ShouldBeNull();
            summary.Member!.ActiveLoans.ShouldBe(2);
            summary.Member.OverdueLoans.ShouldBe(1);
            summary.Member.MaxActiveLoans.ShouldBe(3);
            summary.Member.CurrentLoans[0].Id.ShouldBe(overdue.Id); // most urgent first
        }
    }

    [Fact]
    public async Task Staff_dashboard_statistics_are_consistent_and_react_to_a_new_loan()
    {
        var before = (await (await _librarian.GetAsync("/api/v1/dashboard/summary")).ReadAsAsync<DashboardSummaryDto>()).Staff!;
        var (member, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using (member)
        {
            var loan = await BorrowAsync(member, await _catalog.BookAsync());

            var summary = await (await _librarian.GetAsync("/api/v1/dashboard/summary")).ReadAsAsync<DashboardSummaryDto>();
            var after = summary.Staff!;

            summary.Member.ShouldBeNull();
            (after.AvailableCopies + after.CopiesOnLoan + after.CopiesUnavailable).ShouldBe(after.TotalCopies);
            after.TotalTitles.ShouldBeGreaterThan(before.TotalTitles);
            after.ActiveLoans.ShouldBeGreaterThan(before.ActiveLoans);
            after.RecentTransactions.ShouldContain(l => l.Id == loan.Id);
        }
    }

    private static async Task<LoanDto> BorrowAsync(HttpClient member, BookDetailsDto book) =>
        await (await member.PostJsonAsync("/api/v1/loans/borrow", new { bookId = book.Id })).ReadAsAsync<LoanDto>();

    private async Task<PagedResult<LoanDto>> StaffHistoryAsync(string query) =>
        await (await _librarian.GetAsync($"/api/v1/loans?{query}")).ReadAsAsync<PagedResult<LoanDto>>();

    private static async Task<PagedResult<LoanDto>> MyLoansAsync(HttpClient member, string query) =>
        await (await member.GetAsync($"/api/v1/loans/me?{query}")).ReadAsAsync<PagedResult<LoanDto>>();

    /// <summary>Moves a loan 30 days into the past so it is overdue (time travel at the data level).</summary>
    private async Task MakeOverdueAsync(long loanId)
    {
        await using var db = fixture.Database.CreateDbContext();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE loans SET borrowed_at = borrowed_at - interval '30 days', due_at = due_at - interval '30 days' WHERE id = {loanId}");
    }
}
