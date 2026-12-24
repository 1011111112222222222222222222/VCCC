using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace VCC.Services;

public static class HighScaleProductHelper
{
    public sealed record ProductCardDto(
        int Id,
        string Name,
        string? Slug,
        decimal Price,
        string? ImageUrl,
        int? CategoryId
    );

    public sealed record PagedResult<T>(
        IReadOnlyList<T> Items,
        int PageSize,
        int? NextCursorId,
        bool HasMore
    );

    public static async Task<PagedResult<T>> ToKeysetPageAsync<T>(
        this IQueryable<T> query,
        Func<T, int> idSelector,
        int pageSize = 24,
        CancellationToken ct = default) where T : class
    {
        var rawList = await query
            .AsNoTracking()
            .Take(pageSize + 1)
            .ToListAsync(ct);

        bool hasMore = rawList.Count > pageSize;
        if (hasMore)
        {
            rawList.RemoveAt(rawList.Count - 1);
        }

        int? nextCursor = rawList.Count > 0 ? idSelector(rawList[^1]) : null;
        return new PagedResult<T>(rawList, pageSize, nextCursor, hasMore);
    }

    public static async Task<T> GetOrCreateFastAsync<T>(
        IMemoryCache cache,
        string cacheKey,
        Func<Task<T>> factory,
        int seconds = 60)
    {
        if (cache.TryGetValue(cacheKey, out T? cached) && cached is not null)
        {
            return cached;
        }

        var data = await factory();
        cache.Set(cacheKey, data, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(seconds)
        });
        return data;
    }
}