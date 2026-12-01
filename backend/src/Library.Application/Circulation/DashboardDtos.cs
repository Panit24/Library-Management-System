namespace Library.Application.Circulation;

public sealed record MemberDashboardDto(
    int ActiveLoans,
    int OverdueLoans,
    int DueSoon,
    int ReturnedLoans,
    int MaxActiveLoans,
    IReadOnlyList<LoanDto> CurrentLoans);

public sealed record StaffDashboardDto(
    int TotalTitles,
    int TotalCopies,
    int AvailableCopies,
    int CopiesOnLoan,
    int CopiesUnavailable,
    int ActiveLoans,
    int OverdueLoans,
    int ActiveMembers,
    int LoansLast30Days,
    IReadOnlyList<LoanDto> RecentTransactions,
    IReadOnlyList<LoanDto> OverdueLoansList);

/// <summary>Role-aware: members get <see cref="Member"/>, librarians/admins get <see cref="Staff"/>.</summary>
public sealed record DashboardSummaryDto(string Role, MemberDashboardDto? Member, StaffDashboardDto? Staff);

/// <summary>Read-only aggregate queries for the dashboard (a "query service": no entities, no unit of work).</summary>
public interface IDashboardQueries
{
    Task<MemberDashboardDto> GetMemberDashboardAsync(long userId, int maxActiveLoans, DateTimeOffset now, CancellationToken cancellationToken);

    Task<StaffDashboardDto> GetStaffDashboardAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
