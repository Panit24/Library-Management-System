using Library.Domain.Common;

namespace Library.Domain.Catalog;

/// <summary>
/// A PHYSICAL copy of a <see cref="Book"/>, identified by a barcode and stored on a <see cref="Shelf"/>.
/// The status transitions below are the in-memory guard; the database enforces the same rules
/// atomically (conditional UPDATE + partial unique index) to stay correct under concurrency.
/// </summary>
public sealed class BookCopy : Entity, IAuditable, ISoftDeletable
{
    public BookCopy(string barcode, long shelfId, DateOnly acquiredOn)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(barcode);
        Barcode = barcode.Trim().ToUpperInvariant();
        ShelfId = shelfId;
        AcquiredOn = acquiredOn;
        Status = CopyStatus.Available;
    }

    public long BookId { get; private set; }

    public Book? Book { get; private set; }

    public string Barcode { get; private set; }

    public long ShelfId { get; private set; }

    public Shelf? Shelf { get; private set; }

    public CopyStatus Status { get; private set; }

    public DateOnly AcquiredOn { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public bool IsDeleted => DeletedAt is not null;

    public void MoveToShelf(long shelfId) => ShelfId = shelfId;

    /// <summary>Staff-controlled status changes (Available / Maintenance / Lost). OnLoan is set only by borrowing.</summary>
    public void ChangeStatus(CopyStatus newStatus)
    {
        if (newStatus == CopyStatus.OnLoan)
        {
            throw new DomainException("A copy is put on loan by borrowing it, not by changing its status.");
        }

        if (Status == CopyStatus.OnLoan)
        {
            throw new DomainException("The copy is on loan; process its return first.");
        }

        Status = newStatus;
    }

    public void MarkOnLoan()
    {
        if (IsDeleted || Status != CopyStatus.Available)
        {
            throw new DomainException($"Copy {Barcode} is not available for borrowing.");
        }

        Status = CopyStatus.OnLoan;
    }

    public void MarkReturned()
    {
        if (Status != CopyStatus.OnLoan)
        {
            throw new DomainException($"Copy {Barcode} is not on loan.");
        }

        Status = CopyStatus.Available;
    }

    public void MarkDeleted(DateTimeOffset now)
    {
        if (Status == CopyStatus.OnLoan)
        {
            throw new DomainException($"Copy {Barcode} cannot be removed while it is on loan.");
        }

        DeletedAt ??= now;
    }
}
