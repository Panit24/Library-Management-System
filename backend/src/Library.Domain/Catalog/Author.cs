using Library.Domain.Common;

namespace Library.Domain.Catalog;

/// <summary>
/// First and last names are stored separately so the catalog can sort by
/// "author last name" as well as "author full name". FirstName is optional
/// to support single-name authors (e.g. "Homer").
/// </summary>
public sealed class Author : Entity
{
    public Author(string? firstName, string lastName)
    {
        Rename(firstName, lastName);
    }

    public string? FirstName { get; private set; }

    public string LastName { get; private set; } = string.Empty;

    public string FullName => string.IsNullOrWhiteSpace(FirstName) ? LastName : $"{FirstName} {LastName}";

    public void Rename(string? firstName, string lastName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lastName);
        FirstName = string.IsNullOrWhiteSpace(firstName) ? null : firstName.Trim();
        LastName = lastName.Trim();
    }
}
