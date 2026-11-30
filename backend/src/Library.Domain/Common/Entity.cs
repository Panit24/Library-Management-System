namespace Library.Domain.Common;

/// <summary>
/// Base type for entities identified by a database-generated <c>bigint</c> identity key.
/// </summary>
public abstract class Entity
{
    public long Id { get; protected set; }
}
