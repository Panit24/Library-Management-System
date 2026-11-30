using Library.Application.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace Library.Infrastructure.Persistence;

internal static class QueryableExtensions
{
    /// <summary>Runs COUNT(*) and the page query (OFFSET/LIMIT). The query MUST already be ordered deterministically.</summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, int page, int pageSize, CancellationToken cancellationToken)
    {
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<T>(items, page, pageSize, total);
    }

    /// <summary>Escapes LIKE wildcards in user input and wraps it as a "contains" pattern.</summary>
    public static string ToContainsPattern(this string value) =>
        "%" + value.Trim().Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal) + "%";
}
