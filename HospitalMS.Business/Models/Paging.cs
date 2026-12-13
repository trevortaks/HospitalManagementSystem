using System.Collections;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Models;

/// <summary>Which page of a list to return. Out-of-range values are clamped, never rejected.</summary>
public sealed record PageRequest
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 200;

    public PageRequest(int? page = null, int? pageSize = null)
    {
        Page = Math.Max(1, page ?? 1);
        PageSize = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);
    }

    public int Page { get; }
    public int PageSize { get; }
}

/// <summary>Paging details of a <see cref="PagedResult{T}"/>, without its item type (for views and headers).</summary>
public interface IPagedResult
{
    int Page { get; }
    int PageSize { get; }
    int TotalCount { get; }
    int TotalPages { get; }
    bool HasPrevious { get; }
    bool HasNext { get; }

    /// <summary>1-based position of the first item on this page (0 when empty).</summary>
    int FirstItem { get; }

    /// <summary>1-based position of the last item on this page (0 when empty).</summary>
    int LastItem { get; }
}

/// <summary>
/// One page of a list plus the paging details. It is itself the list of this page's items, so a
/// view written for <c>IReadOnlyList&lt;T&gt;</c> keeps working; <see cref="TotalCount"/> is the
/// count across all pages.
/// </summary>
public sealed class PagedResult<T>(IReadOnlyList<T> items, int page, int pageSize, int totalCount)
    : IPagedResult, IReadOnlyList<T>
{
    public IReadOnlyList<T> Items { get; } = items;
    public int Page { get; } = page;
    public int PageSize { get; } = pageSize;
    public int TotalCount { get; } = totalCount;
    public int TotalPages => TotalCount == 0 ? 1 : (TotalCount + PageSize - 1) / PageSize;
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
    public int FirstItem => Items.Count == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastItem => Items.Count == 0 ? 0 : FirstItem + Items.Count - 1;

    public int Count => Items.Count;
    public T this[int index] => Items[index];
    public IEnumerator<T> GetEnumerator() => Items.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

public static class PagingExtensions
{
    /// <summary>
    /// Counts the query, then loads only the requested page. The query must already be ordered,
    /// with a unique last key, so pages don't overlap or skip rows. A page past the end is
    /// clamped to the last page.
    /// </summary>
    public static async Task<PagedResult<TResult>> ToPagedResultAsync<TEntity, TResult>(
        this IQueryable<TEntity> orderedQuery,
        PageRequest request,
        Func<TEntity, TResult> map,
        CancellationToken cancellationToken = default)
    {
        var total = await orderedQuery.CountAsync(cancellationToken);
        var lastPage = Math.Max(1, (total + request.PageSize - 1) / request.PageSize);
        var page = Math.Min(request.Page, lastPage);

        var entities = await orderedQuery
            .Skip((page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<TResult>(entities.Select(map).ToArray(), page, request.PageSize, total);
    }
}
