using Library.Domain.Catalog;
using Library.Domain.Common;

namespace Library.UnitTests.Domain;

public class BookCopyTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    private static BookCopy NewCopy() => new(" lib-1 ", shelfId: 1, new DateOnly(2024, 1, 1));

    [Fact]
    public void New_copy_is_available_and_barcode_is_normalized()
    {
        var copy = NewCopy();

        copy.Status.ShouldBe(CopyStatus.Available);
        copy.Barcode.ShouldBe("LIB-1");
    }

    [Fact]
    public void MarkOnLoan_then_MarkReturned_round_trips_to_available()
    {
        var copy = NewCopy();

        copy.MarkOnLoan();
        copy.Status.ShouldBe(CopyStatus.OnLoan);

        copy.MarkReturned();
        copy.Status.ShouldBe(CopyStatus.Available);
    }

    [Theory]
    [InlineData(CopyStatus.Maintenance)]
    [InlineData(CopyStatus.Lost)]
    public void Unavailable_copy_cannot_be_put_on_loan(CopyStatus status)
    {
        var copy = NewCopy();
        copy.ChangeStatus(status);

        Should.Throw<DomainException>(copy.MarkOnLoan);
    }

    [Fact]
    public void Copy_already_on_loan_cannot_be_borrowed_again()
    {
        var copy = NewCopy();
        copy.MarkOnLoan();

        Should.Throw<DomainException>(copy.MarkOnLoan);
    }

    [Fact]
    public void Status_cannot_be_set_to_on_loan_manually() =>
        Should.Throw<DomainException>(() => NewCopy().ChangeStatus(CopyStatus.OnLoan));

    [Fact]
    public void Copy_on_loan_cannot_be_deleted_or_have_status_changed()
    {
        var copy = NewCopy();
        copy.MarkOnLoan();

        Should.Throw<DomainException>(() => copy.MarkDeleted(Now));
        Should.Throw<DomainException>(() => copy.ChangeStatus(CopyStatus.Lost));
    }

    [Fact]
    public void Deleted_copy_cannot_be_borrowed()
    {
        var copy = NewCopy();
        copy.MarkDeleted(Now);

        copy.IsDeleted.ShouldBeTrue();
        Should.Throw<DomainException>(copy.MarkOnLoan);
    }
}
