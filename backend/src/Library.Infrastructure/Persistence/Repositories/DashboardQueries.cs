using Library.Application.Circulation;
using Library.Domain.Catalog;
using Library.Domain.Circulation;
using Library.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Library.Infrastructure.Persistence.Repositories;

/// <summary>Aggregate counts for the dashboard. Each number is a single indexed COUNT query.</summary>
internal sealed class DashboardQueries(LibraryDbContext context) : IDashboardQueries
{
    private static readonly TimeSpan DueSoonWindow = TimeSpan.FromDays(3);

    public async Task<MemberDashboardDto> GetMemberDashboardAsync(long userId, int maxActiveLoans, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var mine = context.Loans.AsNoTracking().Where(l => l.BorrowerId == userId);
        var active = mine.Where(l => l.Status == LoanStatus.Active);
        var dueSoonLimit = now.Add(DueSoonWindow);

        var current = await LoanRepository.History(context)
            .Where(l => l.BorrowerId == userId && l.Status == LoanStatus.Active)
            .OrderBy(l => l.DueAt)
            .Select(LoanRepository.ToDto(now))
            .ToListAsync(cancellationToken);

        return new MemberDashboardDto(
            ActiveLoans: current.Count,
            OverdueLoans: await active.CountAsync(l => l.DueAt < now, cancellationToken),
            DueSoon: await active.CountAsync(l => l.DueAt >= now && l.DueAt < dueSoonLimit, cancellationToken),
            ReturnedLoans: await mine.CountAsync(l => l.Status == LoanStatus.Returned, cancellationToken),
            MaxActiveLoans: maxActiveLoans,
            CurrentLoans: current);
    }

    public async Task<StaffDashboardDto> GetStaffDashboardAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var copies = context.BookCopies.AsNoTracking();
        var activeLoans = context.Loans.AsNoTracking().Where(l => l.Status == LoanStatus.Active);
        var since = now.AddDays(-30);

        var totalCopies = await copies.CountAsync(cancellationToken);
        var available = await copies.CountAsync(c => c.Status == CopyStatus.Available, cancellationToken);
        var onLoan = await copies.CountAsync(c => c.Status == CopyStatus.OnLoan, cancellationToken);

        var recent = await LoanRepository.History(context)
            .OrderByDescending(l => l.ReturnedAt ?? l.BorrowedAt).ThenByDescending(l => l.Id)
            .Take(10)
            .Select(LoanRepository.ToDto(now))
            .ToListAsync(cancellationToken);

        var overdue = await LoanRepository.History(context)
            .Where(l => l.Status == LoanStatus.Active && l.DueAt < now)
            .OrderBy(l => l.DueAt)
            .Take(10)
            .Select(LoanRepository.ToDto(now))
            .ToListAsync(cancellationToken);

        return new StaffDashboardDto(
            TotalTitles: await context.Books.CountAsync(cancellationToken),
            TotalCopies: totalCopies,
            AvailableCopies: available,
            CopiesOnLoan: onLoan,
            CopiesUnavailable: totalCopies - available - onLoan,
            ActiveLoans: await activeLoans.CountAsync(cancellationToken),
            OverdueLoans: await activeLoans.CountAsync(l => l.DueAt < now, cancellationToken),
            ActiveMembers: await context.Users.CountAsync(u => u.IsActive && u.RoleId == Role.MemberId, cancellationToken),
            LoansLast30Days: await context.Loans.CountAsync(l => l.BorrowedAt >= since, cancellationToken),
            RecentTransactions: recent,
            OverdueLoansList: overdue);
    }
}
