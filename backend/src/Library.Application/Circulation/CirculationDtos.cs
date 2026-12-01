using Library.Application.Common.Models;

namespace Library.Application.Circulation;

/// <summary>Status shown to users. "Overdue" is derived at query time: Active AND due date in the past.</summary>
public enum LoanDisplayStatus
{
    Active,
    Overdue,
    Returned,
}

/// <summary>Member self-service: borrow any available copy of a title.</summary>
public sealed record BorrowRequest(long BookId);

/// <summary>Librarian at the desk: lend a specific physical copy (scanned barcode or id) to a user.</summary>
public sealed record AssignLoanRequest(long UserId, long? CopyId, string? Barcode);

public sealed record LoanDto(
    long Id,
    long BookId,
    string BookTitle,
    string BookIsbn,
    long CopyId,
    string CopyBarcode,
    long BorrowerId,
    string BorrowerName,
    string BorrowerEmail,
    long IssuedById,
    string IssuedByName,
    long? ReturnedToId,
    string? ReturnedToName,
    DateTimeOffset BorrowedAt,
    DateTimeOffset DueAt,
    DateTimeOffset? ReturnedAt,
    LoanDisplayStatus Status);

/// <summary>Transaction history filters (Phase 8). Staff may filter by any user; members only see their own.</summary>
public sealed record LoanSearchCriteria : IPagedQuery
{
    public long? UserId { get; init; }

    public long? BookId { get; init; }

    public LoanDisplayStatus? Status { get; init; }

    /// <summary>Borrowed on or after this instant.</summary>
    public DateTimeOffset? From { get; init; }

    /// <summary>Borrowed before this instant.</summary>
    public DateTimeOffset? To { get; init; }

    /// <summary>Free text: book title / ISBN / copy barcode / borrower name or email.</summary>
    public string? Q { get; init; }

    /// <summary>newest (default) | oldest | due_asc</summary>
    public string? Sort { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = Paging.DefaultPageSize;
}
