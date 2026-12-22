using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VCC.Application.Common;
using VCC.Application.Sales;
using VCC.Contracts.Common;
using VCC.Contracts.Identity;
using VCC.Contracts.Sales;

namespace VCC.Api.Controllers;

[ApiController, Route("api/sales/orders")]
public class OrdersController(IDispatcher bus) : ControllerBase
{
    /// <summary>Guest checkout / RFQ. If a customer token is sent, the order is linked to that user.</summary>
    [HttpPost, AllowAnonymous]
    public Task<OrderDto> Place(CreateOrderRequest r, CancellationToken ct)
    {
        var userId = User.FindFirst("typ")?.Value == "customer" ? User.FindFirst("sub")?.Value : null;
        return bus.Send(new PlaceOrderCommand(r, userId), ct);
    }

    [HttpGet("mine"), Authorize(Roles = Roles.Customer)]
    public Task<List<OrderDto>> Mine(CancellationToken ct) => bus.Query(new ListMyOrdersQuery(User.FindFirst("sub")!.Value), ct);

    [HttpGet, Authorize(Roles = Roles.Staff)]
    public Task<PagedResult<OrderDto>> List([FromQuery] OrderQuery q, CancellationToken ct) => bus.Query(new ListOrdersQuery(q), ct);

    [HttpGet("{id}"), Authorize(Roles = Roles.Staff)]
    public Task<OrderDto> Get(string id, CancellationToken ct) => bus.Query(new GetOrderQuery(id), ct);

    [HttpPut("{id}"), Authorize(Roles = Roles.Staff)]
    public Task<OrderDto> Update(string id, UpdateOrderRequest r, CancellationToken ct) => bus.Send(new UpdateOrderCommand(id, r), ct);
}
