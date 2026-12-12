using Microsoft.EntityFrameworkCore;

namespace Punchcard.Api.Common;

/// <summary>
/// One slice of a list: the rows of the page and whether there is a next one. No total count: counting a filtered
/// list costs a second query, and the screen only needs "more".
/// </summary>
public sealed record SliceResponse<T>(IReadOnlyList<T> Content, bool HasMore);

public static class Slices
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    /// <summary>Page from 1. Reads one row more than the page to know if there is a next slice.</summary>
    public static async Task<SliceResponse<T>> ToSliceAsync<T>(
        this IQueryable<T> query,
        int? page,
        int? pageSize,
        CancellationToken ct
    )
    {
        var size = pageSize ?? DefaultPageSize;
        var rows = await query.Skip(((page ?? 1) - 1) * size).Take(size + 1).ToListAsync(ct);
        return rows.Count > size ? new SliceResponse<T>(rows[..size], true) : new SliceResponse<T>(rows, false);
    }
}
