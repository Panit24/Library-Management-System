using Library.Domain.Common;

namespace Library.Domain.Catalog;

/// <summary>A physical location in the library where copies are stored.</summary>
public sealed class Shelf : Entity
{
    public Shelf(string code, string name, string? floor, string? section)
    {
        Update(code, name, floor, section);
    }

    /// <summary>Short unique label printed on the shelf, e.g. "A-01".</summary>
    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Floor { get; private set; }

    public string? Section { get; private set; }

    public void Update(string code, string name, string? floor, string? section)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Code = code.Trim().ToUpperInvariant();
        Name = name.Trim();
        Floor = string.IsNullOrWhiteSpace(floor) ? null : floor.Trim();
        Section = string.IsNullOrWhiteSpace(section) ? null : section.Trim();
    }
}
