using System.Linq.Expressions;
using Library.Application.Catalog;
using Library.Application.Common.Models;
using Library.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace Library.Infrastructure.Persistence.Repositories;

/// <summary>
/// Catalog search: the WHOLE filter is composed as one IQueryable and executed by PostgreSQL
/// (never filtered in memory or in the browser). Every user value becomes a SQL parameter,
/// and LIKE wildcards in user input are escaped, so the query is injection-safe.
/// </summary>
internal sealed partial class BookRepository
{
    // Linguistic, case-insensitive-first ordering regardless of the database's default collation
    // (a "C" collation would sort "Zebra" before "apple").
    private const string SortCollation = "und-x-icu";
    private const string Escape = @"\";

    public Task<PagedResult<BookSummaryDto>> SearchAsync(BookSearchCriteria criteria, CancellationToken cancellationToken)
    {
        var query = ApplyFilters(context.Books.AsNoTracking(), criteria);
        return ApplySort(query, criteria.SortOrder)
            .Select(ToSummary)
            .ToPagedResultAsync(criteria.Page, criteria.PageSize, cancellationToken);
    }

    private static IQueryable<Book> ApplyFilters(IQueryable<Book> query, BookSearchCriteria c)
    {
        if (!string.IsNullOrWhiteSpace(c.Q))
        {
            var text = c.Q.ToContainsPattern();
            var normalizedIsbn = IsbnRules.Normalize(c.Q);
            // "-" or " " normalize to an empty ISBN, whose "%%" pattern would match EVERY book: skip that clause then.
            var isbn = normalizedIsbn.Length > 0 ? normalizedIsbn.ToContainsPattern() : null;
            query = query.Where(b =>
                EF.Functions.ILike(b.Title, text, Escape)
                || (isbn != null && EF.Functions.ILike(b.Isbn, isbn, Escape))
                || b.Authors.Any(a =>
                    EF.Functions.ILike(a.Author!.LastName, text, Escape)
                    || EF.Functions.ILike(a.Author.FirstName!, text, Escape)
                    || EF.Functions.ILike(a.Author.FirstName + " " + a.Author.LastName, text, Escape)));
        }

        if (!string.IsNullOrWhiteSpace(c.Title))
        {
            var title = c.Title.ToContainsPattern();
            query = query.Where(b => EF.Functions.ILike(b.Title, title, Escape));
        }

        if (!string.IsNullOrWhiteSpace(c.Author))
        {
            var author = c.Author.ToContainsPattern();
            query = query.Where(b => b.Authors.Any(a =>
                EF.Functions.ILike(a.Author!.LastName, author, Escape)
                || EF.Functions.ILike(a.Author.FirstName!, author, Escape)
                || EF.Functions.ILike(a.Author.FirstName + " " + a.Author.LastName, author, Escape)));
        }

        if (!string.IsNullOrWhiteSpace(c.Isbn))
        {
            var normalized = IsbnRules.Normalize(c.Isbn);
            query = normalized.Length == 0
                ? query.Where(_ => false) // only separators: matches no ISBN (instead of all)
                : query.Where(b => EF.Functions.ILike(b.Isbn, normalized.ToContainsPattern(), Escape));
        }

        // ---- Category boolean logic -----------------------------------------------------------------------
        if (c.CategoriesAny is { Length: > 0 } any)
        {
            query = query.Where(b => b.Categories.Any(cat => any.Contains(cat.Id)));                       // OR
        }

        if (c.CategoriesAll is { Length: > 0 })
        {
            var all = c.CategoriesAll.Distinct().ToArray();
            var required = all.Length;
            query = query.Where(b => b.Categories.Count(cat => all.Contains(cat.Id)) == required);       // AND
        }

        if (c.CategoriesExclude is { Length: > 0 } excluded)
        {
            query = query.Where(b => !b.Categories.Any(cat => excluded.Contains(cat.Id)));               // NOT
        }

        // ---- Availability: a title matches when at least one of its copies has one of the statuses -----
        if (c.Statuses is { Length: > 0 } statuses)
        {
            query = query.Where(b => b.Copies.Any(copy => statuses.Contains(copy.Status)));              // OR
        }

        return query;
    }

    private static IOrderedQueryable<Book> ApplySort(IQueryable<Book> query, BookSort sort) => sort switch
    {
        // Every ordering ends with a unique key (Id) so pages never overlap or skip rows.
        BookSort.TitleDesc => query.OrderByDescending(TitleKey).ThenByDescending(b => b.Id),
        BookSort.AuthorLastAsc => query.OrderBy(PrimaryLastName).ThenBy(PrimaryFirstName).ThenBy(TitleKey).ThenBy(b => b.Id),
        BookSort.AuthorLastDesc => query.OrderByDescending(PrimaryLastName).ThenByDescending(PrimaryFirstName).ThenBy(TitleKey).ThenBy(b => b.Id),
        BookSort.AuthorFullAsc => query.OrderBy(PrimaryFullName).ThenBy(TitleKey).ThenBy(b => b.Id),
        BookSort.AuthorFullDesc => query.OrderByDescending(PrimaryFullName).ThenBy(TitleKey).ThenBy(b => b.Id),
        _ => query.OrderBy(TitleKey).ThenBy(b => b.Id),
    };

    // Sort keys. Author sorting uses the PRIMARY author (author_order = 1), assumption A1.
    private static readonly Expression<Func<Book, string>> TitleKey = b => EF.Functions.Collate(b.Title, SortCollation);

    private static readonly Expression<Func<Book, string?>> PrimaryLastName = b =>
        b.Authors.Where(a => a.AuthorOrder == 1).Select(a => EF.Functions.Collate(a.Author!.LastName, SortCollation)).FirstOrDefault();

    private static readonly Expression<Func<Book, string?>> PrimaryFirstName = b =>
        b.Authors.Where(a => a.AuthorOrder == 1).Select(a => EF.Functions.Collate(a.Author!.FirstName ?? string.Empty, SortCollation)).FirstOrDefault();

    private static readonly Expression<Func<Book, string?>> PrimaryFullName = b =>
        b.Authors.Where(a => a.AuthorOrder == 1)
            .Select(a => EF.Functions.Collate(a.Author!.FirstName == null ? a.Author.LastName : a.Author.FirstName + " " + a.Author.LastName, SortCollation))
            .FirstOrDefault();

    private static readonly Expression<Func<Book, BookSummaryDto>> ToSummary = b => new BookSummaryDto(
        b.Id,
        b.Isbn,
        b.Title,
        b.Authors.OrderBy(a => a.AuthorOrder)
            .Select(a => a.Author!.FirstName == null ? a.Author.LastName : a.Author.FirstName + " " + a.Author.LastName)
            .ToList(),
        b.Publisher!.Name,
        b.PublicationYear,
        b.Categories.OrderBy(c => c.Name).Select(c => new CategoryDto(c.Id, c.Name, c.Slug)).ToList(),
        b.Copies.Count(),
        b.Copies.Count(c => c.Status == CopyStatus.Available),
        b.Copies.Any(c => c.Status == CopyStatus.Available) ? BookAvailability.Available : BookAvailability.Unavailable);
}
