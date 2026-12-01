using Library.Application.Circulation;
using Library.Application.Common.Exceptions;
using Library.Application.Common.Interfaces;
using Library.Application.Identity;
using Library.Domain.Catalog;
using Library.Domain.Circulation;
using Library.Domain.Common;
using Library.Domain.Identity;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Library.UnitTests.Application;

/// <summary>Borrow/return business rules in isolation: repositories and the clock are faked.</summary>
public class LoanServiceTests
{
    private const long MemberId = 10;
    private const long BookId = 100;

    private readonly ILoanRepository _loans = Substitute.For<ILoanRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
    private readonly User _member = new("m@x.com", "hash", "Mia", "Member", Role.MemberId);
    private readonly LoanService _sut;

    public LoanServiceTests()
    {
        // The fake unit of work simply runs the transactional delegate.
        _unitOfWork.ExecuteInTransactionAsync(Arg.Any<Func<CancellationToken, Task<Loan>>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<CancellationToken, Task<Loan>>>()(CancellationToken.None));
        _currentUser.RequireUserId().Returns(MemberId);
        _currentUser.UserId.Returns(MemberId);
        _users.GetByIdAsync(MemberId, Arg.Any<CancellationToken>()).Returns(_member);
        _loans.BookExistsAsync(BookId, Arg.Any<CancellationToken>()).Returns(true);
        _loans.GetDtoAsync(Arg.Any<long>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(call => Dto(call.Arg<long>(), MemberId));

        var validators = new ServiceValidators();
        _sut = new LoanService(_loans, _users, _unitOfWork, _currentUser, _clock,
            Options.Create(new LoanPolicyOptions { LoanPeriodDays = 14, MaxActiveLoansPerUser = 2 }),
            validators.Get<BorrowRequest>(), validators.Get<AssignLoanRequest>());
    }

    [Fact]
    public async Task Borrow_available_copy_opens_loan_with_due_date_and_marks_copy_on_loan()
    {
        var copy = new BookCopy("LIB-1", 1, new DateOnly(2024, 1, 1));
        _loans.ClaimAvailableCopyAsync(BookId, Arg.Any<CancellationToken>()).Returns(copy);

        await _sut.BorrowAsync(new BorrowRequest(BookId), default);

        _loans.Received(1).Add(Arg.Is<Loan>(l =>
            l.BorrowerId == MemberId && l.DueAt == _clock.GetUtcNow().AddDays(14) && l.Status == LoanStatus.Active));
        copy.Status.ShouldBe(CopyStatus.OnLoan);
        await _loans.Received(1).LockUserAsync(MemberId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Borrow_is_rejected_when_no_copy_is_available()
    {
        _loans.ClaimAvailableCopyAsync(BookId, Arg.Any<CancellationToken>()).Returns((BookCopy?)null);

        await Should.ThrowAsync<ConflictException>(() => _sut.BorrowAsync(new BorrowRequest(BookId), default));
        _loans.DidNotReceive().Add(Arg.Any<Loan>());
    }

    [Fact]
    public async Task Borrow_is_rejected_for_duplicate_active_loan_of_same_title()
    {
        _loans.HasActiveLoanForBookAsync(MemberId, BookId, Arg.Any<CancellationToken>()).Returns(true);

        (await Should.ThrowAsync<ConflictException>(() => _sut.BorrowAsync(new BorrowRequest(BookId), default)))
            .Message.ShouldContain("already has an active loan");
        await _loans.DidNotReceive().ClaimAvailableCopyAsync(Arg.Any<long>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Borrow_is_rejected_when_limit_reached()
    {
        _loans.CountActiveLoansAsync(MemberId, Arg.Any<CancellationToken>()).Returns(2);

        (await Should.ThrowAsync<ConflictException>(() => _sut.BorrowAsync(new BorrowRequest(BookId), default)))
            .Message.ShouldContain("limit");
    }

    [Fact]
    public async Task Borrow_is_rejected_for_deactivated_account()
    {
        _member.Deactivate();

        await Should.ThrowAsync<ConflictException>(() => _sut.BorrowAsync(new BorrowRequest(BookId), default));
    }

    [Fact]
    public async Task Borrow_unknown_book_is_not_found()
    {
        _loans.BookExistsAsync(BookId, Arg.Any<CancellationToken>()).Returns(false);

        await Should.ThrowAsync<NotFoundException>(() => _sut.BorrowAsync(new BorrowRequest(BookId), default));
    }

    [Fact]
    public async Task Assign_copy_that_is_not_available_is_rejected_by_the_domain()
    {
        var copy = new BookCopy("LIB-1", 1, new DateOnly(2024, 1, 1));
        copy.ChangeStatus(CopyStatus.Lost);
        _loans.LockCopyAsync(5, Arg.Any<CancellationToken>()).Returns(copy);

        await Should.ThrowAsync<DomainException>(() => _sut.AssignAsync(new AssignLoanRequest(MemberId, 5, null), default));
    }

    [Fact]
    public async Task Return_own_loan_closes_it_and_frees_the_copy()
    {
        var (loan, copy) = ActiveLoan(borrowerId: MemberId);

        await _sut.ReturnAsync(1, default);

        loan.Status.ShouldBe(LoanStatus.Returned);
        loan.ReturnedAt.ShouldBe(_clock.GetUtcNow());
        copy.Status.ShouldBe(CopyStatus.Available);
    }

    [Fact]
    public async Task Return_already_returned_loan_is_rejected()
    {
        var (loan, copy) = ActiveLoan(borrowerId: MemberId);
        loan.Return(copy, MemberId, _clock.GetUtcNow());

        await Should.ThrowAsync<DomainException>(() => _sut.ReturnAsync(1, default));
    }

    [Fact]
    public async Task Member_cannot_return_another_members_loan()
    {
        ActiveLoan(borrowerId: 999);
        _currentUser.IsStaff.Returns(false);

        await Should.ThrowAsync<NotFoundException>(() => _sut.ReturnAsync(1, default));
    }

    [Fact]
    public async Task Staff_can_return_any_loan()
    {
        var (loan, _) = ActiveLoan(borrowerId: 999);
        _currentUser.IsStaff.Returns(true);
        _loans.GetDtoAsync(1, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(Dto(1, 999));

        await _sut.ReturnAsync(1, default);

        loan.ReturnedToId.ShouldBe(MemberId); // the staff member processing the return
    }

    private (Loan Loan, BookCopy Copy) ActiveLoan(long borrowerId)
    {
        var copy = new BookCopy("LIB-9", 1, new DateOnly(2024, 1, 1));
        var loan = Loan.Open(copy, borrowerId, borrowerId, _clock.GetUtcNow().AddDays(-3), TimeSpan.FromDays(14));
        _loans.LockLoanAsync(1, Arg.Any<CancellationToken>()).Returns(loan);
        _loans.LockCopyAsync(loan.CopyId, Arg.Any<CancellationToken>()).Returns(copy);
        return (loan, copy);
    }

    private static LoanDto Dto(long id, long borrowerId) => new(
        id, BookId, "Book", "9780000000000", 1, "LIB-1", borrowerId, "Mia Member", "m@x.com", borrowerId, "Mia Member",
        null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(14), null, LoanDisplayStatus.Active);
}
