namespace Library.Domain.Common;

/// <summary>
/// Entities that are never physically deleted because historical records (loans) reference them.
/// Soft-deleted rows are hidden from normal queries by an EF Core global query filter.
/// </summary>
public interface ISoftDeletable
{
    DateTimeOffset? DeletedAt { get; }

    bool IsDeleted => DeletedAt is not null;
}
