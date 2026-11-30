using Library.Domain.Catalog;
using Library.Domain.Circulation;
using Library.Domain.Common;

namespace Library.UnitTests.Domain;

public class LoanTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan LoanPeriod = TimeSpan.FromDays(14);

    private static BookCopy AvailableCopy() => new("LIB-1", shelfId: 1, new DateOnly(2024, 1, 1));

    [Fact]
    public void Open_on_available_copy_creates_active_loan_and_marks_copy_on_loan()
    {
        var copy = AvailableCopy();

        var loan = Loan.Open(copy, borrowerId: 10, issuedById: 10, Now, LoanPeriod);

        loan.Status.ShouldBe(LoanStatus.Active);
        loan.BorrowedAt.ShouldBe(Now);
        loan.DueAt.ShouldBe(Now.AddDays(14));
        loan.ReturnedAt.ShouldBeNull();
        copy.Status.ShouldBe(CopyStatus.OnLoan);
    }

    [Fact]
    public void Open_on_unavailable_copy_is_rejected()
    {
        var copy = AvailableCopy();
        copy.ChangeStatus(CopyStatus.Maintenance);

        Should.Throw<DomainException>(() => Loan.Open(copy, 10, 10, Now, LoanPeriod));
    }

    [Fact]
    public void Open_twice_on_same_copy_is_rejected()
    {
        var copy = AvailableCopy();
        Loan.Open(copy, borrowerId: 10, issuedById: 10, Now, LoanPeriod);

        Should.Throw<DomainException>(() => Loan.Open(copy, borrowerId: 11, issuedById: 11, Now, LoanPeriod));
    }

    [Fact]
    public void Return_closes_loan_records_receiver_and_frees_copy()
    {
        var copy = AvailableCopy();
        var loan = Loan.Open(copy, borrowerId: 10, issuedById: 10, Now, LoanPeriod);

        loan.Return(copy, returnedToId: 2, Now.AddDays(3));

        loan.Status.ShouldBe(LoanStatus.Returned);
        loan.ReturnedAt.ShouldBe(Now.AddDays(3));
        loan.ReturnedToId.ShouldBe(2);
        copy.Status.ShouldBe(CopyStatus.Available);
    }

    [Fact]
    public void Returning_an_already_returned_loan_is_rejected()
    {
        var copy = AvailableCopy();
        var loan = Loan.Open(copy, 10, 10, Now, LoanPeriod);
        loan.Return(copy, 2, Now.AddDays(1));

        Should.Throw<DomainException>(() => loan.Return(copy, 2, Now.AddDays(2)))
            .Message.ShouldContain("already been returned");
    }

    [Fact]
    public void Overdue_is_derived_from_due_date_and_status()
    {
        var copy = AvailableCopy();
        var loan = Loan.Open(copy, 10, 10, Now, LoanPeriod);

        loan.IsOverdue(Now.AddDays(13)).ShouldBeFalse();
        loan.IsOverdue(Now.AddDays(15)).ShouldBeTrue();

        loan.Return(copy, 2, Now.AddDays(20));
        loan.IsOverdue(Now.AddDays(30)).ShouldBeFalse(); // returned loans are never overdue
    }

    [Fact]
    public void Loan_period_must_be_positive() =>
        Should.Throw<ArgumentOutOfRangeException>(() => Loan.Open(AvailableCopy(), 10, 10, Now, TimeSpan.Zero));
}
