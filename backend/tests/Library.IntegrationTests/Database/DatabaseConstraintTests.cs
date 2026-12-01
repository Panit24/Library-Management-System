using Library.Domain.Identity;
using Library.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Library.IntegrationTests.Database;

/// <summary>
/// The database must protect integrity ON ITS OWN, even if application code is bypassed or buggy.
/// Each test writes raw SQL that the schema has to reject (xUnit version of database/tests/verify-constraints.sql).
/// </summary>
[Collection(ApiCollection.Name)]
public class DatabaseConstraintTests(ApiFixture fixture) : IAsyncLifetime
{
    private const string UniqueViolation = "23505";
    private const string ForeignKeyViolation = "23503";
    private const string CheckViolation = "23514";

    private long _bookId;
    private long _otherBookId;
    private long _copyId;
    private long _secondCopyId;
    private long _memberId;
    private long _otherMemberId;

    public async Task InitializeAsync()
    {
        var (librarian, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Librarian);
        using (librarian)
        {
            var catalog = new CatalogBuilder(librarian);
            var book = await catalog.BookAsync(copies: 2);
            _bookId = book.Id;
            _copyId = book.Copies[0].Id;
            _secondCopyId = book.Copies[1].Id;
            _otherBookId = (await catalog.BookAsync()).Id;
        }

        _memberId = (await fixture.CreateUserAsync(RoleNames.Member)).Id;
        _otherMemberId = (await fixture.CreateUserAsync(RoleNames.Member)).Id;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task A_copy_cannot_have_two_open_loans()
    {
        await OpenLoanAsync(_copyId, _bookId, _memberId);

        var error = await RejectsAsync(() => OpenLoanAsync(_copyId, _bookId, _otherMemberId));

        error.SqlState.ShouldBe(UniqueViolation);
        error.ConstraintName.ShouldBe("ux_loans_active_copy");
    }

    [Fact]
    public async Task A_user_cannot_hold_two_open_loans_of_the_same_title()
    {
        await OpenLoanAsync(_copyId, _bookId, _memberId);

        var error = await RejectsAsync(() => OpenLoanAsync(_secondCopyId, _bookId, _memberId));

        error.ConstraintName.ShouldBe("ux_loans_active_borrower_book");
    }

    [Fact]
    public async Task Returned_loans_do_not_block_new_ones()
    {
        await OpenLoanAsync(_copyId, _bookId, _memberId);
        await ExecuteAsync($"UPDATE loans SET status = 'Returned', returned_at = now(), returned_to_id = {_memberId} WHERE copy_id = {_copyId} AND returned_at IS NULL");

        await OpenLoanAsync(_copyId, _bookId, _otherMemberId); // must not throw: partial index ignores returned loans
    }

    [Fact]
    public async Task A_loan_book_id_must_match_its_copy() =>
        (await RejectsAsync(() => OpenLoanAsync(_copyId, _otherBookId, _memberId))).SqlState.ShouldBe(ForeignKeyViolation);

    [Theory]
    [InlineData("status = 'Returned'")]                       // returned without return date
    [InlineData("due_at = borrowed_at - interval '1 day'")]   // due before borrowed
    [InlineData("status = 'Lost'")]                           // unknown status
    public async Task Loan_check_constraints_reject_inconsistent_rows(string assignment)
    {
        await OpenLoanAsync(_copyId, _bookId, _memberId);

        var error = await RejectsAsync(() => ExecuteAsync($"UPDATE loans SET {assignment} WHERE copy_id = {_copyId}"));

        error.SqlState.ShouldBe(CheckViolation);
    }

    [Fact]
    public async Task Users_with_loan_history_cannot_be_deleted()
    {
        await OpenLoanAsync(_copyId, _bookId, _memberId);

        (await RejectsAsync(() => ExecuteAsync($"DELETE FROM users WHERE id = {_memberId}"))).SqlState.ShouldBe(ForeignKeyViolation);
    }

    [Fact]
    public async Task Copy_status_and_isbn_format_are_checked()
    {
        (await RejectsAsync(() => ExecuteAsync($"UPDATE book_copies SET status = 'Borrowed' WHERE id = {_copyId}"))).SqlState.ShouldBe(CheckViolation);
        (await RejectsAsync(() => ExecuteAsync($"UPDATE books SET isbn = '978-04411727' WHERE id = {_bookId}"))).SqlState.ShouldBe(CheckViolation);
    }

    [Fact]
    public async Task Emails_are_unique_regardless_of_case()
    {
        await using var db = fixture.Database.CreateDbContext();
        var email = await db.Users.Where(u => u.Id == _memberId).Select(u => u.Email).SingleAsync();

        var error = await RejectsAsync(() => ExecuteAsync(
            $"INSERT INTO users (email, password_hash, first_name, last_name, role_id, created_at, updated_at) VALUES ('{email.ToUpperInvariant()}', 'x', 'A', 'B', 3, now(), now())"));

        error.SqlState.ShouldBe(UniqueViolation);
    }

    [Fact]
    public async Task Author_order_is_unique_per_book_when_the_transaction_commits()
    {
        await using var connection = new NpgsqlConnection(fixture.Database.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var insert = new NpgsqlCommand(
            $"INSERT INTO book_authors (book_id, author_id, author_order) SELECT {_bookId}, id, 1 FROM authors WHERE id NOT IN (SELECT author_id FROM book_authors WHERE book_id = {_bookId}) LIMIT 1",
            connection, transaction);
        await insert.ExecuteNonQueryAsync(); // accepted for now: the constraint is DEFERRABLE INITIALLY DEFERRED

        var error = await Should.ThrowAsync<PostgresException>(() => transaction.CommitAsync()); // ...checked at COMMIT
        error.ConstraintName.ShouldBe("ux_book_authors_book_order");
    }

    private Task OpenLoanAsync(long copyId, long bookId, long borrowerId) => ExecuteAsync(
        $"INSERT INTO loans (copy_id, book_id, borrower_id, issued_by_id, borrowed_at, due_at, status) " +
        $"VALUES ({copyId}, {bookId}, {borrowerId}, {borrowerId}, now(), now() + interval '14 days', 'Active')");

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(fixture.Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static Task<PostgresException> RejectsAsync(Func<Task> action) => Should.ThrowAsync<PostgresException>(action);
}
