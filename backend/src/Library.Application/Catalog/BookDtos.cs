using Library.Domain.Catalog;

namespace Library.Application.Catalog;

/// <summary>Title-level availability, DERIVED from the copies (never stored).</summary>
public enum BookAvailability
{
    Available,
    Unavailable,
}

public sealed record NewCopyRequest(string Barcode, long ShelfId, DateOnly? AcquiredOn);

public sealed record CreateBookRequest(
    string Isbn,
    string Title,
    long PublisherId,
    int PublicationYear,
    string? Description,
    IReadOnlyList<long> AuthorIds,
    IReadOnlyList<long> CategoryIds,
    IReadOnlyList<NewCopyRequest>? Copies);

public sealed record UpdateBookRequest(
    string Isbn,
    string Title,
    long PublisherId,
    int PublicationYear,
    string? Description,
    IReadOnlyList<long> AuthorIds,
    IReadOnlyList<long> CategoryIds);

/// <summary>Staff-controlled copy changes: move to another shelf and/or set Available / Maintenance / Lost.</summary>
public sealed record UpdateCopyRequest(long ShelfId, CopyStatus Status);

public sealed record BookCopyDto(
    long Id,
    string Barcode,
    CopyStatus Status,
    long ShelfId,
    string ShelfCode,
    string ShelfName,
    DateOnly AcquiredOn);

public sealed record BookDetailsDto(
    long Id,
    string Isbn,
    string Title,
    string? Description,
    int PublicationYear,
    PublisherDto Publisher,
    IReadOnlyList<AuthorDto> Authors,
    IReadOnlyList<CategoryDto> Categories,
    int TotalCopies,
    int AvailableCopies,
    BookAvailability Availability,
    IReadOnlyList<BookCopyDto> Copies,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>One row of the catalog search results (Phase 6).</summary>
public sealed record BookSummaryDto(
    long Id,
    string Isbn,
    string Title,
    IReadOnlyList<string> Authors,
    string Publisher,
    int PublicationYear,
    IReadOnlyList<CategoryDto> Categories,
    int TotalCopies,
    int AvailableCopies,
    BookAvailability Availability);
