using FluentValidation;
using Library.Application.Common.Models;
using Library.Application.Common.Validation;
using Library.Domain.Catalog;

namespace Library.Application.Catalog;

/// <summary>
/// Catalog search request (bound from the query string). Groups are combined with AND:
/// <c>text AND (any of CategoriesAny) AND (all of CategoriesAll) AND NOT (any of CategoriesExclude) AND (any of Statuses)</c>.
/// </summary>
public sealed record BookSearchCriteria : IPagedQuery
{
    /// <summary>Free text matched against title, author name and ISBN.</summary>
    public string? Q { get; init; }

    public string? Title { get; init; }

    public string? Author { get; init; }

    /// <summary>Hyphens/spaces are ignored; partial ISBNs match.</summary>
    public string? Isbn { get; init; }

    /// <summary>OR: the book is in at least one of these categories.</summary>
    public long[]? CategoriesAny { get; init; }

    /// <summary>AND: the book is in every one of these categories (e.g. Sci-Fi AND Fantasy).</summary>
    public long[]? CategoriesAll { get; init; }

    /// <summary>NOT: the book is in none of these categories.</summary>
    public long[]? CategoriesExclude { get; init; }

    /// <summary>OR: at least one physical copy has one of these statuses (e.g. Available OR OnLoan).</summary>
    public CopyStatus[]? Statuses { get; init; }

    /// <summary>title_asc (default) | title_desc | author_last_asc | author_last_desc | author_full_asc | author_full_desc</summary>
    public string? Sort { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = Paging.DefaultPageSize;

    public BookSort SortOrder => BookSortParser.Parse(Sort);
}

public enum BookSort
{
    TitleAsc,
    TitleDesc,
    AuthorLastAsc,
    AuthorLastDesc,
    AuthorFullAsc,
    AuthorFullDesc,
}

public static class BookSortParser
{
    public static IReadOnlyDictionary<string, BookSort> Values { get; } = new Dictionary<string, BookSort>(StringComparer.OrdinalIgnoreCase)
    {
        ["title_asc"] = BookSort.TitleAsc,
        ["title_desc"] = BookSort.TitleDesc,
        ["author_last_asc"] = BookSort.AuthorLastAsc,
        ["author_last_desc"] = BookSort.AuthorLastDesc,
        ["author_full_asc"] = BookSort.AuthorFullAsc,
        ["author_full_desc"] = BookSort.AuthorFullDesc,
    };

    public static bool IsValid(string? value) => string.IsNullOrWhiteSpace(value) || Values.ContainsKey(value);

    public static BookSort Parse(string? value) =>
        string.IsNullOrWhiteSpace(value) ? BookSort.TitleAsc : Values.TryGetValue(value, out var sort) ? sort : BookSort.TitleAsc;
}

internal sealed class BookSearchCriteriaValidator : AbstractValidator<BookSearchCriteria>
{
    private const int MaxFilterItems = 50;

    public BookSearchCriteriaValidator()
    {
        this.AddPagingRules();
        RuleFor(x => x.Q).MaximumLength(200);
        RuleFor(x => x.Title).MaximumLength(200);
        RuleFor(x => x.Author).MaximumLength(200);
        RuleFor(x => x.Isbn).MaximumLength(20);
        RuleFor(x => x.Sort).Must(BookSortParser.IsValid)
            .WithMessage($"Sort must be one of: {string.Join(", ", BookSortParser.Values.Keys)}.");

        RuleFor(x => x.CategoriesAny).Must(ValidIds).WithMessage($"Up to {MaxFilterItems} positive category ids.");
        RuleFor(x => x.CategoriesAll).Must(ValidIds).WithMessage($"Up to {MaxFilterItems} positive category ids.");
        RuleFor(x => x.CategoriesExclude).Must(ValidIds).WithMessage($"Up to {MaxFilterItems} positive category ids.");
        RuleForEach(x => x.Statuses).IsInEnum();

        // A category that is both required and excluded can never match: almost certainly a client bug.
        RuleFor(x => x.CategoriesExclude)
            .Must((criteria, excluded) => excluded is null
                || !excluded.Intersect((criteria.CategoriesAny ?? []).Concat(criteria.CategoriesAll ?? [])).Any())
            .WithMessage("A category cannot be both included and excluded.");
    }

    private static bool ValidIds(long[]? ids) => ids is null || (ids.Length <= MaxFilterItems && ids.All(id => id > 0));
}
