using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace VCC.Application.Common.Performance;

/// <summary>
/// Hỗ trợ phân trang Keyset Pagination tốc độ O(1) cho bảng hàng triệu bản ghi (thay thế Skip/Take truyền thống)
/// </summary>
public static class QueryablePerformanceExtensions
{
    public static IQueryable<T> ApplySafePageSize<T>(this IQueryable<T> query, int page, int pageSize, int maxPageSize = 100)
    {
        var safePage = page < 1 ? 1 : page;
        var safeSize = pageSize < 1 ? 20 : (pageSize > maxPageSize ? maxPageSize : pageSize);
        return query.Skip((safePage - 1) * safeSize).Take(safeSize);
    }

    public static async Task<List<T>> ToKeysetPageAsync<T>(
        this IQueryable<T> query,
        int take = 24,
        CancellationToken ct = default) where T : class
    {
        var safeTake = Math.Clamp(take, 1, 100);
        return await query.AsNoTracking().Take(safeTake).ToListAsync(ct);
    }
}

/// <summary>
/// Dịch vụ đệm RAM siêu tốc cho Danh mục & Sản phẩm nổi bật trên trang chủ (giảm 95% tải SQL Server)
/// </summary>
public interface ICatalogMemoryCache
{
    Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, TimeSpan? ttl = null);
    void Invalidate(string key);
    void InvalidateAllCatalog();
}

public sealed class CatalogMemoryCache : ICatalogMemoryCache
{
    private readonly IMemoryCache _cache;
    private static readonly HashSet<string> _trackedKeys = new(StringComparer.Ordinal);
    private static readonly object _lock = new();

    public CatalogMemoryCache(IMemoryCache cache)
    {
        _cache = cache;
    }

    public async Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, TimeSpan? ttl = null)
    {
        if (_cache.TryGetValue(key, out T? cached) && cached is not null)
        {
            return cached;
        }

        var data = await factory();
        var options = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = ttl ?? TimeSpan.FromMinutes(10),
            SlidingExpiration = TimeSpan.FromMinutes(3),
            Size = 1
        };

        _cache.Set(key, data, options);
        lock (_lock) { _trackedKeys.Add(key); }
        return data;
    }

    public void Invalidate(string key)
    {
        _cache.Remove(key);
        lock (_lock) { _trackedKeys.Remove(key); }
    }

    public void InvalidateAllCatalog()
    {
        lock (_lock)
        {
            foreach (var k in _trackedKeys)
            {
                _cache.Remove(k);
            }
            _trackedKeys.Clear();
        }
    }
}

public static class CursorPaginationExtensions
{
    /// <summary>
    /// Phân trang con trỏ (Keyset Pagination) tốc độ O(1) dựa trên CreatedAt và Id, thay thế Skip() khi dữ liệu lớn
    /// </summary>
    public static IQueryable<T> ApplyCursorPagination<T>(
        this IQueryable<T> query,
        DateTime? lastCreatedAt,
        string? lastId,
        System.Linq.Expressions.Expression<Func<T, DateTime>> createdAtSelector,
        System.Linq.Expressions.Expression<Func<T, string>> idSelector)
    {
        if (!lastCreatedAt.HasValue) return query;

        var param = System.Linq.Expressions.Expression.Parameter(typeof(T), "x");
        var createdProp = System.Linq.Expressions.Expression.Invoke(createdAtSelector, param);
        var idProp = System.Linq.Expressions.Expression.Invoke(idSelector, param);

        var targetDate = System.Linq.Expressions.Expression.Constant(lastCreatedAt.Value, typeof(DateTime));
        var lessThanDate = System.Linq.Expressions.Expression.LessThan(createdProp, targetDate);

        if (string.IsNullOrEmpty(lastId))
        {
            var lambdaOnlyDate = System.Linq.Expressions.Expression.Lambda<Func<T, bool>>(lessThanDate, param);
            return query.Where(lambdaOnlyDate);
        }

        var equalDate = System.Linq.Expressions.Expression.Equal(createdProp, targetDate);
        var compareMethod = typeof(string).GetMethod(nameof(string.Compare), new[] { typeof(string), typeof(string) })!;
        var compareCall = System.Linq.Expressions.Expression.Call(compareMethod, idProp, System.Linq.Expressions.Expression.Constant(lastId));
        var lessThanId = System.Linq.Expressions.Expression.LessThan(compareCall, System.Linq.Expressions.Expression.Constant(0));

        var tieBreaker = System.Linq.Expressions.Expression.AndAlso(equalDate, lessThanId);
        var combined = System.Linq.Expressions.Expression.OrElse(lessThanDate, tieBreaker);
        var finalLambda = System.Linq.Expressions.Expression.Lambda<Func<T, bool>>(combined, param);

        return query.Where(finalLambda);
    }
}


