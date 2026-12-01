using FluentValidation;
using Library.Application.Common.Interfaces;
using Library.Application.Common.Models;
using Microsoft.Extensions.Options;

namespace Library.Application.Circulation;

public interface IHistoryService
{
    /// <summary>Complete borrowing/return history (staff).</summary>
    Task<PagedResult<LoanDto>> SearchAsync(LoanSearchCriteria criteria, CancellationToken ct);

    /// <summary>The caller's own history. Any UserId in the criteria is ignored.</summary>
    Task<PagedResult<LoanDto>> GetMyLoansAsync(LoanSearchCriteria criteria, CancellationToken ct);

    Task<DashboardSummaryDto> GetDashboardAsync(CancellationToken ct);
}

/// <summary>Transaction history and dashboard (read side of the Circulation module).</summary>
public sealed class HistoryService(
    ILoanRepository loans,
    IDashboardQueries dashboard,
    ICurrentUser currentUser,
    TimeProvider clock,
    IOptions<LoanPolicyOptions> policy,
    IValidator<LoanSearchCriteria> validator) : IHistoryService
{
    public async Task<PagedResult<LoanDto>> SearchAsync(LoanSearchCriteria criteria, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(criteria, ct);
        return await loans.SearchAsync(criteria, clock.GetUtcNow(), ct);
    }

    public async Task<PagedResult<LoanDto>> GetMyLoansAsync(LoanSearchCriteria criteria, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        var own = criteria with { UserId = currentUser.RequireUserId() }; // never trust a client-supplied user id here
        await validator.ValidateAndThrowAsync(own, ct);
        return await loans.SearchAsync(own, clock.GetUtcNow(), ct);
    }

    public async Task<DashboardSummaryDto> GetDashboardAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var role = currentUser.Role ?? string.Empty;
        return currentUser.IsStaff
            ? new DashboardSummaryDto(role, null, await dashboard.GetStaffDashboardAsync(now, ct))
            : new DashboardSummaryDto(role, await dashboard.GetMemberDashboardAsync(currentUser.RequireUserId(), policy.Value.MaxActiveLoansPerUser, now, ct), null);
    }
}
