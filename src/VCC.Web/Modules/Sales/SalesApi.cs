using VCC.Contracts.Common;
using VCC.Contracts.Sales;
using VCC.Web.Services;

namespace VCC.Web.Modules.Sales;

public class SalesApi(HttpClient http, AuthSession session) : ApiClientBase(http, session)
{
    public Task<ApiResult<OrderDto>> CreateAsync(CreateOrderRequest r) => PostAsync<OrderDto>("api/sales/orders", r);
    public Task<ApiResult<List<OrderDto>>> MineAsync() => GetAsync<List<OrderDto>>("api/sales/orders/mine");
    public Task<ApiResult<PagedResult<OrderDto>>> ListAsync(OrderQuery q) =>
        GetAsync<PagedResult<OrderDto>>("api/sales/orders" + Qs(("status", q.Status), ("orderType", q.OrderType), ("search", q.Search), ("page", q.Page), ("pageSize", q.PageSize)));
    public Task<ApiResult<OrderDto>> GetAsync(string id) => GetAsync<OrderDto>($"api/sales/orders/{Uri.EscapeDataString(id)}");
    public Task<ApiResult<OrderDto>> UpdateAsync(string id, UpdateOrderRequest r) => PutAsync<OrderDto>($"api/sales/orders/{Uri.EscapeDataString(id)}", r);
}
