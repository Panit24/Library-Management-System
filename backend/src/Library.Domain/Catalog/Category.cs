using Library.Domain.Common;

namespace Library.Domain.Catalog;

/// <summary>A genre/category. A book can belong to many categories (enables AND / OR / NOT filters).</summary>
public sealed class Category : Entity
{
    public Category(string name, string slug)
    {
        Update(name, slug);
    }

    public string Name { get; private set; } = string.Empty;

    /// <summary>URL-friendly identifier, e.g. "science-fiction".</summary>
    public string Slug { get; private set; } = string.Empty;

    public void Update(string name, string slug)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);
        Name = name.Trim();
        Slug = slug.Trim().ToLowerInvariant();
    }
}
