using System.Linq.Expressions;
using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>What the long lists have in common: search words, an order that never varies, and one page at a time.</summary>
public static class Paging
{
    private const int MaxPageSize = 100;
    private const int MaxWords = 8;

    /// <summary>Each word becomes a condition of its own, so their number is limited.</summary>
    public static IEnumerable<string> Words(string? text) =>
        (text ?? "").ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Take(MaxWords);

    public static IOrderedQueryable<T> By<T, TKey>(this IQueryable<T> query, Expression<Func<T, TKey>> key, bool descending) =>
        descending ? query.OrderByDescending(key) : query.OrderBy(key);

    public static IOrderedQueryable<T> Then<T, TKey>(this IOrderedQueryable<T> query, Expression<Func<T, TKey>> key, bool descending) =>
        descending ? query.ThenByDescending(key) : query.ThenBy(key);

    /// <summary>A page after the last one gives the last one: rows may have gone since the link was made.</summary>
    public static async Task<PagedResult<TResult>> ToPageAsync<T, TResult>(
        this IOrderedQueryable<T> query, int page, int pageSize, Func<T, TResult> map, CancellationToken cancellationToken) where T : class
    {
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var total = await query.CountAsync(cancellationToken);
        page = Math.Clamp(page, 1, Math.Max(1, (total + pageSize - 1) / pageSize));
        // Rows that sort the same would otherwise jump between pages.
        var rows = await query.ThenBy(x => EF.Property<Guid>(x, "Id"))
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<TResult>([.. rows.Select(map)], total, page, pageSize);
    }
}
