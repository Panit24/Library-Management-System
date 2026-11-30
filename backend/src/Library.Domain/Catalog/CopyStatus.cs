namespace Library.Domain.Catalog;

/// <summary>
/// Availability status of a PHYSICAL copy. Stored as text in PostgreSQL (readable in pgAdmin,
/// safe to reorder) and protected by a CHECK constraint.
/// </summary>
public enum CopyStatus
{
    Available,
    OnLoan,
    Maintenance,
    Lost,
}
