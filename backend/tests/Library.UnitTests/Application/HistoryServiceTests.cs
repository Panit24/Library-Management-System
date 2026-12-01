using Library.Application.Circulation;
using Library.Application.Common.Interfaces;
using Library.Application.Common.Models;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Library.UnitTests.Application;

public class HistoryServiceTests
{
    private readonly ILoanRepository _loans = Substitute.For<ILoanRepository>();
    private readonly IDashboardQueries _dashboard = Substitute.For<IDashboardQueries>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly HistoryService _sut;

    public HistoryServiceTests()
    {
        _currentUser.RequireUserId().Returns(42);
        _loans.SearchAsync(Arg.Any<LoanSearchCriteria>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<LoanDto>([], 1, 20, 0));
        _sut = new HistoryService(_loans, _dashboard, _currentUser, TimeProvider.System,
            Options.Create(new LoanPolicyOptions()), new ServiceValidators().Get<LoanSearchCriteria>());
    }

    [Fact]
    public async Task My_loans_always_uses_the_callers_id_ignoring_the_request()
    {
        await _sut.GetMyLoansAsync(new LoanSearchCriteria { UserId = 7 }, default);

        await _loans.Received(1).SearchAsync(Arg.Is<LoanSearchCriteria>(c => c.UserId == 42), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Dashboard_for_staff_returns_staff_statistics_only()
    {
        _currentUser.IsStaff.Returns(true);
        _currentUser.Role.Returns("Librarian");

        var summary = await _sut.GetDashboardAsync(default);

        summary.Member.ShouldBeNull();
        await _dashboard.Received(1).GetStaffDashboardAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await _dashboard.DidNotReceive().GetMemberDashboardAsync(Arg.Any<long>(), Arg.Any<int>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }
}
