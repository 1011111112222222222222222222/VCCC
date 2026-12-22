using Microsoft.EntityFrameworkCore;
using VCC.Application.Common;
using VCC.Contracts.Common;
using VCC.Contracts.Sales;

namespace VCC.Application.Sales;

public record ListOrdersQuery(OrderQuery Filter) : IQuery<PagedResult<OrderDto>>;

public class ListOrdersHandler(IReadDbContext db) : IQueryHandler<ListOrdersQuery, PagedResult<OrderDto>>
{
    public async Task<PagedResult<OrderDto>> Handle(ListOrdersQuery request, CancellationToken ct)
    {
        var q = request.Filter;
        var query = db.Orders.Include(o => o.Items).AsQueryable();
        if (!string.IsNullOrWhiteSpace(q.Status)) query = query.Where(o => o.Status == q.Status);
        if (!string.IsNullOrWhiteSpace(q.OrderType)) query = query.Where(o => o.OrderType == q.OrderType);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(o => o.OrderNumber.Contains(s) || o.CustomerName.Contains(s) || o.CustomerPhone.Contains(s) || o.CustomerEmail.Contains(s));
        }
        var page = Math.Max(1, q.Page); var size = Math.Clamp(q.PageSize, 1, 100);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(o => o.CreatedAt).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new PagedResult<OrderDto> { Items = rows.Select(OrderMapper.ToDto).ToList(), Total = total, Page = page, PageSize = size };
    }
}

public record GetOrderQuery(string Id) : IQuery<OrderDto>;

public class GetOrderHandler(IReadDbContext db) : IQueryHandler<GetOrderQuery, OrderDto>
{
    public async Task<OrderDto> Handle(GetOrderQuery q, CancellationToken ct)
        => OrderMapper.ToDto(await db.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == q.Id, ct) ?? throw AppException.NotFound("Không tìm thấy đơn hàng."));
}

public record ListMyOrdersQuery(string UserId) : IQuery<List<OrderDto>>;

public class ListMyOrdersHandler(IReadDbContext db) : IQueryHandler<ListMyOrdersQuery, List<OrderDto>>
{
    public async Task<List<OrderDto>> Handle(ListMyOrdersQuery q, CancellationToken ct)
        => (await db.Orders.Include(o => o.Items).Where(o => o.UserId == q.UserId).OrderByDescending(o => o.CreatedAt).ToListAsync(ct))
            .Select(OrderMapper.ToDto).ToList();
}
