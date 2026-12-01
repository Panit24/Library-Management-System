using FluentValidation;
using Library.Application.Common.Exceptions;
using Library.Application.Common.Interfaces;
using Library.Application.Identity;
using Library.Domain.Catalog;
using Library.Domain.Circulation;
using Microsoft.Extensions.Options;

namespace Library.Application.Circulation;

public interface ILoanService
{
    Task<LoanDto> BorrowAsync(BorrowRequest request, CancellationToken ct);

    Task<LoanDto> AssignAsync(AssignLoanRequest request, CancellationToken ct);

    Task<LoanDto> ReturnAsync(long loanId, CancellationToken ct);

    Task<LoanDto> GetAsync(long loanId, CancellationToken ct);
}

/// <summary>
/// Borrowing and returning. Each operation is ONE database transaction that locks rows in a fixed order
/// (user → copy → loan) so concurrent requests are serialized where they conflict and never deadlock.
/// </summary>
public sealed class LoanService(
    ILoanRepository loans,
    IUserRepository users,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider clock,
    IOptions<LoanPolicyOptions> policy,
    IValidator<BorrowRequest> borrowValidator,
    IValidator<AssignLoanRequest> assignValidator) : ILoanService
{
    public async Task<LoanDto> BorrowAsync(BorrowRequest request, CancellationToken ct)
    {
        await borrowValidator.ValidateAndThrowAsync(request, ct);
        var memberId = currentUser.RequireUserId();

        var loan = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await EnsureCanBorrowAsync(memberId, request.BookId, token);

            if (!await loans.BookExistsAsync(request.BookId, token))
            {
                throw new NotFoundException("Book", request.BookId);
            }

            var copy = await loans.ClaimAvailableCopyAsync(request.BookId, token)
                ?? throw new ConflictException("No copies of this book are currently available.");

            return Open(copy, borrowerId: memberId, issuedById: memberId);
        }, ct);

        return await GetAsync(loan.Id, ct);
    }

    public async Task<LoanDto> AssignAsync(AssignLoanRequest request, CancellationToken ct)
    {
        await assignValidator.ValidateAndThrowAsync(request, ct);
        var librarianId = currentUser.RequireUserId();

        var loan = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await loans.LockUserAsync(request.UserId, token); // same lock order as self-borrow: user → copy
            var copy = request.CopyId is long copyId
                ? await loans.LockCopyAsync(copyId, token)
                : await loans.LockCopyByBarcodeAsync(request.Barcode!, token);
            if (copy is null)
            {
                throw new NotFoundException(request.CopyId is not null ? $"Copy '{request.CopyId}' was not found." : $"Copy with barcode '{request.Barcode}' was not found.");
            }

            await EnsureCanBorrowAsync(request.UserId, copy.BookId, token);
            return Open(copy, borrowerId: request.UserId, issuedById: librarianId); // domain rejects a copy that isn't Available
        }, ct);

        return await GetAsync(loan.Id, ct);
    }

    public async Task<LoanDto> ReturnAsync(long loanId, CancellationToken ct)
    {
        var callerId = currentUser.RequireUserId();

        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var loan = await loans.LockLoanAsync(loanId, token);

            // Members may only return their own loans. Someone else's loan is reported as "not found"
            // (404, not 403) so members can't discover which loan ids exist.
            if (loan is null || (!currentUser.IsStaff && loan.BorrowerId != callerId))
            {
                throw new NotFoundException("Loan", loanId);
            }

            var copy = await loans.LockCopyAsync(loan.CopyId, token)
                ?? throw new ConflictException("The copy for this loan no longer exists.");

            loan.Return(copy, returnedToId: callerId, clock.GetUtcNow()); // domain: "already returned" → 409
            return loan;
        }, ct);

        return await GetAsync(loanId, ct);
    }

    public async Task<LoanDto> GetAsync(long loanId, CancellationToken ct)
    {
        var loan = await loans.GetDtoAsync(loanId, clock.GetUtcNow(), ct);
        if (loan is null || (!currentUser.IsStaff && loan.BorrowerId != currentUser.RequireUserId()))
        {
            throw new NotFoundException("Loan", loanId);
        }

        return loan;
    }

    /// <summary>Borrower rules shared by self-borrow and desk assignment. Must run inside the transaction.</summary>
    private async Task EnsureCanBorrowAsync(long borrowerId, long bookId, CancellationToken ct)
    {
        await loans.LockUserAsync(borrowerId, ct);

        var borrower = await users.GetByIdAsync(borrowerId, ct) ?? throw new NotFoundException("User", borrowerId);
        if (!borrower.IsActive)
        {
            throw new ConflictException("The account is deactivated and cannot borrow books.");
        }

        var max = policy.Value.MaxActiveLoansPerUser;
        if (await loans.CountActiveLoansAsync(borrowerId, ct) >= max)
        {
            throw new ConflictException($"Borrowing limit reached: at most {max} active loans.");
        }

        if (await loans.HasActiveLoanForBookAsync(borrowerId, bookId, ct))
        {
            throw new ConflictException("The user already has an active loan of this book.");
        }
    }

    private Loan Open(BookCopy copy, long borrowerId, long issuedById)
    {
        var loan = Loan.Open(copy, borrowerId, issuedById, clock.GetUtcNow(), TimeSpan.FromDays(policy.Value.LoanPeriodDays));
        loans.Add(loan);
        return loan;
    }
}
