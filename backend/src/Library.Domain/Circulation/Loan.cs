using Library.Domain.Catalog;
using Library.Domain.Common;
using Library.Domain.Identity;

namespace Library.Domain.Circulation;

/// <summary>
/// One borrowing transaction: it records the BORROW event (BorrowedAt, IssuedBy) and, later,
/// the RETURN event (ReturnedAt, ReturnedTo). Loans are never deleted: they are the history.
/// </summary>
public sealed class Loan : Entity
{
    // Used by EF Core when materializing rows.
    private Loan()
    {
    }

    private Loan(BookCopy copy, long borrowerId, long issuedById, DateTimeOffset borrowedAt, DateTimeOffset dueAt)
    {
        CopyId = copy.Id;
        BookId = copy.BookId;
        Copy = copy;
        BorrowerId = borrowerId;
        IssuedById = issuedById;
        BorrowedAt = borrowedAt;
        DueAt = dueAt;
        Status = LoanStatus.Active;
    }

    public long CopyId { get; private set; }

    /// <summary>Denormalized from the copy so the database can enforce "one active loan per user per title".</summary>
    public long BookId { get; private set; }

    public BookCopy? Copy { get; private set; }

    public Book? Book { get; private set; }

    public long BorrowerId { get; private set; }

    public User? Borrower { get; private set; }

    /// <summary>User who created the loan: the member (self-borrow) or a librarian (assign).</summary>
    public long IssuedById { get; private set; }

    public User? IssuedBy { get; private set; }

    public long? ReturnedToId { get; private set; }

    public User? ReturnedTo { get; private set; }

    public DateTimeOffset BorrowedAt { get; private set; }

    public DateTimeOffset DueAt { get; private set; }

    public DateTimeOffset? ReturnedAt { get; private set; }

    public LoanStatus Status { get; private set; }

    public bool IsOverdue(DateTimeOffset now) => Status == LoanStatus.Active && DueAt < now;

    /// <summary>Starts a loan and marks the copy as on loan.</summary>
    public static Loan Open(BookCopy copy, long borrowerId, long issuedById, DateTimeOffset now, TimeSpan loanPeriod)
    {
        ArgumentNullException.ThrowIfNull(copy);
        if (loanPeriod <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(loanPeriod), "Loan period must be positive.");
        }

        copy.MarkOnLoan();
        return new Loan(copy, borrowerId, issuedById, now, now.Add(loanPeriod));
    }

    /// <summary>Closes the loan and makes the copy available again.</summary>
    public void Return(BookCopy copy, long returnedToId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(copy);
        if (Status != LoanStatus.Active)
        {
            throw new DomainException("This loan has already been returned.");
        }

        if (copy.Id != CopyId)
        {
            throw new DomainException("The copy does not belong to this loan.");
        }

        copy.MarkReturned();
        ReturnedToId = returnedToId;
        ReturnedAt = now < BorrowedAt ? BorrowedAt : now;
        Status = LoanStatus.Returned;
    }
}
