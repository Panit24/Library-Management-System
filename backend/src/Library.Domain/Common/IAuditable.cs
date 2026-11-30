namespace Library.Domain.Common;

/// <summary>
/// Marks entities whose creation/modification timestamps are maintained automatically
/// by the persistence layer (see AuditableEntityInterceptor). The domain only reads them.
/// </summary>
public interface IAuditable
{
    DateTimeOffset CreatedAt { get; }

    DateTimeOffset UpdatedAt { get; }
}
