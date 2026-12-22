using Microsoft.EntityFrameworkCore;
using VCC.Application.Common;
using VCC.Contracts.Catalog;

namespace VCC.Application.Catalog;

public record GetProductPageQuery(string? AfterId, int Size) : IQuery<List<ProductListItem>>;

public class GetProductPageHandler(IReadDbContext read) : IQueryHandler<GetProductPageQuery, List<ProductListItem>>
{
    public Task<List<ProductListItem>> Handle(GetProductPageQuery q, CancellationToken ct)
    {
        var query = read.Products.AsNoTracking().Where(p => p.IsActive);

        if (!string.IsNullOrEmpty(q.AfterId))
            query = query.Where(p => string.Compare(p.Id, q.AfterId) > 0);

        return query.OrderBy(p => p.Id)
            .Take(Math.Clamp(q.Size, 1, 100))
            .Select(p => new ProductListItem(p.Id, p.TitleVi, p.TitleEn, p.RetailPrice))
            .ToListAsync(ct);
    }
}