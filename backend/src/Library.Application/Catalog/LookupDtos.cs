using Library.Domain.Catalog;

namespace Library.Application.Catalog;

public sealed record AuthorDto(long Id, string? FirstName, string LastName, string FullName)
{
    public static AuthorDto FromEntity(Author a) => new(a.Id, a.FirstName, a.LastName, a.FullName);
}

public sealed record SaveAuthorRequest(string? FirstName, string LastName);

public sealed record PublisherDto(long Id, string Name)
{
    public static PublisherDto FromEntity(Publisher p) => new(p.Id, p.Name);
}

public sealed record SavePublisherRequest(string Name);

public sealed record CategoryDto(long Id, string Name, string Slug)
{
    public static CategoryDto FromEntity(Category c) => new(c.Id, c.Name, c.Slug);
}

/// <summary>If <see cref="Slug"/> is omitted it is generated from the name ("Science Fiction" → "science-fiction").</summary>
public sealed record SaveCategoryRequest(string Name, string? Slug);

public sealed record ShelfDto(long Id, string Code, string Name, string? Floor, string? Section)
{
    public static ShelfDto FromEntity(Shelf s) => new(s.Id, s.Code, s.Name, s.Floor, s.Section);
}

public sealed record SaveShelfRequest(string Code, string Name, string? Floor, string? Section);
