using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using VCC.Application.Common;
using VCC.Contracts.Catalog;
using VCC.Contracts.Common;

namespace VCC.Application.Catalog;

public record ListProductsQuery(ProductQuery Filter) : IQuery<PagedResult<ProductDto>>;

public class ListProductsHandler(IReadDbContext db, IMemoryCache cache) : IQueryHandler<ListProductsQuery, PagedResult<ProductDto>>
{
    public async Task<PagedResult<ProductDto>> Handle(ListProductsQuery request, CancellationToken ct)
    {
        var q = request.Filter;
        var page = Math.Max(1, q.Page);
        var size = Math.Clamp(q.PageSize, 12, 100);

        string? cacheKey = null;
        if (!q.IncludeInactive)
        {
            cacheKey = $"products:list:{q.Category}:{q.IsRetail}:{q.Featured}:{q.Search?.Trim().ToLowerInvariant()}:{page}:{size}";
            if (cache.TryGetValue(cacheKey, out PagedResult<ProductDto>? cached) && cached is not null)
                return cached;
        }

        var query = db.Products.AsNoTracking();
        if (!q.IncludeInactive) query = query.Where(p => p.IsActive);
        if (!string.IsNullOrWhiteSpace(q.Category)) query = query.Where(p => p.Category == q.Category);
        if (q.IsRetail is { } r) query = query.Where(p => p.IsRetail == r);
        if (q.Featured is { } f) query = query.Where(p => p.IsFeatured == f);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(p => p.TitleVi.Contains(s) || p.TitleEn.Contains(s) || p.Slug.Contains(s));
        }

        var total = await query.CountAsync(ct);

        if (total == 0)
        {
            var empty = new PagedResult<ProductDto> { Items = new(), Total = 0, Page = page, PageSize = size };
            if (cacheKey is not null) cache.Set(cacheKey, empty, TimeSpan.FromMinutes(2));
            return empty;
        }

        var totalPages = (int)Math.Ceiling(total / (double)size);
        if (page > totalPages) page = totalPages;

        var rows = await query
            .OrderByDescending(p => p.RetailPrice.HasValue && p.RetailPrice > 0)
            .ThenBy(p => p.SortOrder)
            .ThenBy(p => p.Category)
            .ThenBy(p => p.TitleVi)
            .ThenBy(p => p.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        var result = new PagedResult<ProductDto>
        {
            Items = rows.Select(ProductMapper.ToDto).ToList(),
            Total = total,
            Page = page,
            PageSize = size
        };

        if (cacheKey is not null)
            cache.Set(cacheKey, result, TimeSpan.FromMinutes(2));

        return result;
    }
}

public record GetProductByIdQuery(string Id) : IQuery<ProductDto>;

public class GetProductByIdHandler(IReadDbContext db) : IQueryHandler<GetProductByIdQuery, ProductDto>
{
    public async Task<ProductDto> Handle(GetProductByIdQuery q, CancellationToken ct)
        => ProductMapper.ToDto(await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == q.Id, ct) ?? throw AppException.NotFound("Không tìm thấy sản phẩm."));
}

public record GetProductBySlugQuery(string Slug) : IQuery<ProductDto>;

public class GetProductBySlugHandler(IReadDbContext db, IMemoryCache cache) : IQueryHandler<GetProductBySlugQuery, ProductDto>
{
    public async Task<ProductDto> Handle(GetProductBySlugQuery q, CancellationToken ct)
    {
        var key = $"products:slug:{q.Slug.Trim().ToLowerInvariant()}";
        if (cache.TryGetValue(key, out ProductDto? cached) && cached is not null)
            return cached;

        var entity = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Slug == q.Slug && p.IsActive, ct)
            ?? throw AppException.NotFound("Không tìm thấy sản phẩm.");

        var dto = ProductMapper.ToDto(entity);
        cache.Set(key, dto, TimeSpan.FromMinutes(2));
        return dto;
    }
}

public record ListCategoriesQuery : IQuery<List<string>>;

public class ListCategoriesHandler(IReadDbContext db) : IQueryHandler<ListCategoriesQuery, List<string>>
{
    public Task<List<string>> Handle(ListCategoriesQuery q, CancellationToken ct)
        => db.Products.Where(p => p.IsActive).Select(p => p.Category).Distinct().OrderBy(c => c).ToListAsync(ct);
}