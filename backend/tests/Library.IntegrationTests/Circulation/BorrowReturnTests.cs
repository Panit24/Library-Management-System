using System.Net;
using Library.Application.Catalog;
using Library.Application.Circulation;
using Library.Domain.Catalog;
using Library.Domain.Identity;
using Library.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Library.IntegrationTests.Circulation;

[Collection(ApiCollection.Name)]
public class BorrowReturnTests(ApiFixture fixture) : IAsyncLifetime
{
    private HttpClient _librarian = null!;
    private TestUser _librarianUser = null!;
    private CatalogBuilder _catalog = null!;

    public async Task InitializeAsync()
    {
        (_librarian, _librarianUser) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Librarian);
        _catalog = new CatalogBuilder(_librarian);
    }

    public Task DisposeAsync()
    {
        _librarian.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Member_borrows_an_available_copy_and_availability_is_updated()
    {
        var book = await _catalog.BookAsync(copies: 2);
        var (member, user) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using (member)
        {
            var response = await member.PostJsonAsync("/api/v1/loans/borrow", new { bookId = book.Id });
            var loan = await response.ReadAsAsync<LoanDto>();

            response.StatusCode.ShouldBe(HttpStatusCode.Created);
            loan.BorrowerId.ShouldBe(user.Id);
            loan.IssuedById.ShouldBe(user.Id);
            loan.Status.ShouldBe(LoanDisplayStatus.Active);
            loan.DueAt.ShouldBe(loan.BorrowedAt.AddDays(14), TimeSpan.FromSeconds(1));

            var after = await (await member.GetAsync($"/api/v1/books/{book.Id}")).ReadAsAsync<BookDetailsDto>();
            after.AvailableCopies.ShouldBe(1);
            after.Copies.Single(c => c.Id == loan.CopyId).Status.ShouldBe(CopyStatus.OnLoan);
        }
    }

    [Fact]
    public async Task Borrowing_is_rejected_when_no_copy_is_available()
    {
        var book = await _catalog.BookAsync(copies: 1);
        await (await _librarian.PutJsonAsync($"/api/v1/copies/{book.Copies[0].Id}", new { shelfId = book.Copies[0].ShelfId, status = "Maintenance" }))
            .ReadAsAsync<BookDetailsDto>();
        var (member, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using (member)
        {
            var response = await member.PostJsonAsync("/api/v1/loans/borrow", new { bookId = book.Id });

            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await response.Content.ReadAsStringAsync()).ShouldContain("No copies");
        }
    }

    [Fact]
    public async Task Borrowing_an_unknown_book_returns_404() =>
        await WithMemberAsync(async member =>
            (await member.PostJsonAsync("/api/v1/loans/borrow", new { bookId = 987_654_321 })).StatusCode.ShouldBe(HttpStatusCode.NotFound));

    [Fact]
    public async Task Member_cannot_hold_two_copies_of_the_same_title()
    {
        var book = await _catalog.BookAsync(copies: 2);
        await WithMemberAsync(async member =>
        {
            (await member.PostJsonAsync("/api/v1/loans/borrow", new { bookId = book.Id })).StatusCode.ShouldBe(HttpStatusCode.Created);
            var second = await member.PostJsonAsync("/api/v1/loans/borrow", new { bookId = book.Id });

            second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await second.Content.ReadAsStringAsync()).ShouldContain("already has an active loan");
        });
    }

    [Fact]
    public async Task Borrowing_limit_is_enforced()
    {
        var books = new List<BookDetailsDto>();
        for (var i = 0; i < 4; i++)
        {
            books.Add(await _catalog.BookAsync());
        }

        await WithMemberAsync(async member =>
        {
            for (var i = 0; i < 3; i++) // test policy: max 3 active loans
            {
                (await member.PostJsonAsync("/api/v1/loans/borrow", new { bookId = books[i].Id })).StatusCode.ShouldBe(HttpStatusCode.Created);
            }

            var fourth = await member.PostJsonAsync("/api/v1/loans/borrow", new { bookId = books[3].Id });
            fourth.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await fourth.Content.ReadAsStringAsync()).ShouldContain("limit");
        });
    }

    [Fact]
    public async Task Librarian_assigns_a_specific_copy_by_barcode()
    {
        var book = await _catalog.BookAsync(copies: 2);
        var member = await fixture.CreateUserAsync(RoleNames.Member);
        var copy = book.Copies[1];

        var response = await _librarian.PostJsonAsync("/api/v1/loans", new { userId = member.Id, barcode = copy.Barcode.ToLowerInvariant() });
        var loan = await response.ReadAsAsync<LoanDto>();

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        loan.CopyId.ShouldBe(copy.Id);
        loan.BorrowerId.ShouldBe(member.Id);
        loan.IssuedById.ShouldBe(_librarianUser.Id);
    }

    [Fact]
    public async Task Assigning_a_copy_that_is_already_on_loan_returns_409()
    {
        var book = await _catalog.BookAsync(copies: 1);
        var first = await fixture.CreateUserAsync(RoleNames.Member);
        var second = await fixture.CreateUserAsync(RoleNames.Member);
        (await _librarian.PostJsonAsync("/api/v1/loans", new { userId = first.Id, copyId = book.Copies[0].Id })).EnsureSuccessStatusCode();

        var response = await _librarian.PostJsonAsync("/api/v1/loans", new { userId = second.Id, copyId = book.Copies[0].Id });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).ShouldContain("not available");
    }

    [Fact]
    public async Task Deactivated_user_cannot_be_assigned_a_book()
    {
        var book = await _catalog.BookAsync();
        var inactive = await fixture.CreateUserAsync(RoleNames.Member, isActive: false);

        (await _librarian.PostJsonAsync("/api/v1/loans", new { userId = inactive.Id, copyId = book.Copies[0].Id }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Assign_requires_exactly_one_of_copyId_or_barcode() =>
        (await _librarian.PostJsonAsync("/api/v1/loans", new { userId = _librarianUser.Id }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Role_rules_members_cannot_assign_and_staff_use_the_desk_not_self_borrow()
    {
        var book = await _catalog.BookAsync();
        await WithMemberAsync(async member =>
            (await member.PostJsonAsync("/api/v1/loans", new { userId = 1, copyId = book.Copies[0].Id })).StatusCode.ShouldBe(HttpStatusCode.Forbidden));
        (await _librarian.PostJsonAsync("/api/v1/loans/borrow", new { bookId = book.Id })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Member_returns_own_loan_and_copy_becomes_available_again()
    {
        var book = await _catalog.BookAsync(copies: 1);
        await WithMemberAsync(async member =>
        {
            var loan = await (await member.PostJsonAsync("/api/v1/loans/borrow", new { bookId = book.Id })).ReadAsAsync<LoanDto>();

            var returned = await (await member.PostAsync($"/api/v1/loans/{loan.Id}/return", null)).ReadAsAsync<LoanDto>();

            returned.Status.ShouldBe(LoanDisplayStatus.Returned);
            returned.ReturnedAt.ShouldNotBeNull();
            returned.ReturnedToId.ShouldBe(loan.BorrowerId); // self-return (A3)
            var after = await (await member.GetAsync($"/api/v1/books/{book.Id}")).ReadAsAsync<BookDetailsDto>();
            after.AvailableCopies.ShouldBe(1);

            // ...and the same title can be borrowed again (the partial unique index only covers OPEN loans).
            (await member.PostJsonAsync("/api/v1/loans/borrow", new { bookId = book.Id })).StatusCode.ShouldBe(HttpStatusCode.Created);
        });
    }

    [Fact]
    public async Task Returning_twice_returns_409()
    {
        var book = await _catalog.BookAsync();
        await WithMemberAsync(async member =>
        {
            var loan = await (await member.PostJsonAsync("/api/v1/loans/borrow", new { bookId = book.Id })).ReadAsAsync<LoanDto>();
            (await member.PostAsync($"/api/v1/loans/{loan.Id}/return", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

            var again = await member.PostAsync($"/api/v1/loans/{loan.Id}/return", null);
            again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await again.Content.ReadAsStringAsync()).ShouldContain("already been returned");
        });
    }

    [Fact]
    public async Task Member_cannot_see_or_return_someone_elses_loan_but_librarian_can()
    {
        var book = await _catalog.BookAsync();
        var (owner, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        var (stranger, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using (owner)
        using (stranger)
        {
            var loan = await (await owner.PostJsonAsync("/api/v1/loans/borrow", new { bookId = book.Id })).ReadAsAsync<LoanDto>();

            (await stranger.GetAsync($"/api/v1/loans/{loan.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await stranger.PostAsync($"/api/v1/loans/{loan.Id}/return", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

            var returned = await (await _librarian.PostAsync($"/api/v1/loans/{loan.Id}/return", null)).ReadAsAsync<LoanDto>();
            returned.ReturnedToId.ShouldBe(_librarianUser.Id);
            returned.ReturnedToName.ShouldNotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public async Task Book_with_an_active_loan_cannot_be_deleted_until_returned()
    {
        var book = await _catalog.BookAsync();
        var member = await fixture.CreateUserAsync(RoleNames.Member);
        var loan = await (await _librarian.PostJsonAsync("/api/v1/loans", new { userId = member.Id, copyId = book.Copies[0].Id })).ReadAsAsync<LoanDto>();

        (await _librarian.DeleteAsync($"/api/v1/books/{book.Id}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await _librarian.PostAsync($"/api/v1/loans/{loan.Id}/return", null)).EnsureSuccessStatusCode();
        (await _librarian.DeleteAsync($"/api/v1/books/{book.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // History survives the soft delete.
        (await _librarian.GetAsync($"/api/v1/loans/{loan.Id}")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Loan_and_copy_state_are_persisted_consistently()
    {
        var book = await _catalog.BookAsync();
        LoanDto loan = null!;
        await WithMemberAsync(async member =>
            loan = await (await member.PostJsonAsync("/api/v1/loans/borrow", new { bookId = book.Id })).ReadAsAsync<LoanDto>());

        await using var db = fixture.Database.CreateDbContext();
        var row = await db.Loans.SingleAsync(l => l.Id == loan.Id);
        var copy = await db.BookCopies.SingleAsync(c => c.Id == loan.CopyId);
        row.BookId.ShouldBe(book.Id);
        row.ReturnedAt.ShouldBeNull();
        copy.Status.ShouldBe(CopyStatus.OnLoan);
    }

    private async Task WithMemberAsync(Func<HttpClient, Task> test)
    {
        var (member, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Member);
        using (member)
        {
            await test(member);
        }
    }
}
