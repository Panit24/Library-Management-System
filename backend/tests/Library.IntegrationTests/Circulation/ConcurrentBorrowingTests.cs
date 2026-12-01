using System.Net;
using Library.Domain.Circulation;
using Library.Domain.Identity;
using Library.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Library.IntegrationTests.Circulation;

/// <summary>
/// The requirement that matters most: two users can NEVER successfully borrow the same physical copy.
/// Requests are fired truly in parallel against the real API and real PostgreSQL.
/// </summary>
[Collection(ApiCollection.Name)]
public class ConcurrentBorrowingTests(ApiFixture fixture)
{
    [Fact]
    public async Task Twenty_members_race_for_the_last_copy_and_exactly_one_wins()
    {
        var (librarian, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Librarian);
        using var _ = librarian;
        var book = await new CatalogBuilder(librarian).BookAsync(copies: 1);

        var members = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => fixture.CreateAuthenticatedClientAsync(RoleNames.Member)));
        using var start = new ManualResetEventSlim(false);

        var attempts = members.Select(m => Task.Run(async () =>
        {
            start.Wait(); // release all requests at the same instant
            return await m.Client.PostJsonAsync("/api/v1/loans/borrow", new { bookId = book.Id });
        })).ToList();
        start.Set();
        var responses = await Task.WhenAll(attempts);

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(19);
        await AssertSingleActiveLoanAsync(book.Copies[0].Id);

        foreach (var (client, _) in members)
        {
            client.Dispose();
        }
    }

    [Fact]
    public async Task Ten_librarians_assign_the_same_copy_to_different_members_and_exactly_one_wins()
    {
        var (setup, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Librarian);
        using var _ = setup;
        var book = await new CatalogBuilder(setup).BookAsync(copies: 1);
        var copyId = book.Copies[0].Id;

        var librarians = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => fixture.CreateAuthenticatedClientAsync(RoleNames.Librarian)));
        var borrowers = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => fixture.CreateUserAsync(RoleNames.Member)));
        using var start = new ManualResetEventSlim(false);

        var attempts = librarians.Select((l, i) => Task.Run(async () =>
        {
            start.Wait();
            return await l.Client.PostJsonAsync("/api/v1/loans", new { userId = borrowers[i].Id, copyId });
        })).ToList();
        start.Set();
        var responses = await Task.WhenAll(attempts);

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(9);
        await AssertSingleActiveLoanAsync(copyId);

        foreach (var (client, _) in librarians)
        {
            client.Dispose();
        }
    }

    [Fact]
    public async Task One_member_double_clicking_borrow_gets_only_one_copy_even_when_many_are_free()
    {
        var (librarian, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Librarian);
        using var _ = librarian;
        var book = await new CatalogBuilder(librarian).BookAsync(copies: 5);
        var (member, user) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using var __ = member;
        using var start = new ManualResetEventSlim(false);

        var attempts = Enumerable.Range(0, 8).Select(_ => Task.Run(async () =>
        {
            start.Wait();
            return await member.PostJsonAsync("/api/v1/loans/borrow", new { bookId = book.Id });
        })).ToList();
        start.Set();
        var responses = await Task.WhenAll(attempts);

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        await using var db = fixture.Database.CreateDbContext();
        (await db.Loans.CountAsync(l => l.BorrowerId == user.Id && l.Status == LoanStatus.Active)).ShouldBe(1);
    }

    [Fact]
    public async Task Parallel_returns_of_the_same_loan_succeed_only_once()
    {
        var (librarian, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Librarian);
        using var _ = librarian;
        var book = await new CatalogBuilder(librarian).BookAsync();
        var (member, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using var __ = member;
        var loan = await (await member.PostJsonAsync("/api/v1/loans/borrow", new { bookId = book.Id }))
            .ReadAsAsync<Library.Application.Circulation.LoanDto>();
        using var start = new ManualResetEventSlim(false);

        var attempts = Enumerable.Range(0, 6).Select(i => Task.Run(async () =>
        {
            start.Wait();
            return await (i % 2 == 0 ? member : librarian).PostAsync($"/api/v1/loans/{loan.Id}/return", null);
        })).ToList();
        start.Set();
        var responses = await Task.WhenAll(attempts);

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(5);
    }

    private async Task AssertSingleActiveLoanAsync(long copyId)
    {
        await using var db = fixture.Database.CreateDbContext();
        (await db.Loans.CountAsync(l => l.CopyId == copyId && l.ReturnedAt == null)).ShouldBe(1);
    }
}
