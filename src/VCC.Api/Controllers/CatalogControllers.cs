using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VCC.Application.Catalog;
using VCC.Application.Common;
using VCC.Contracts.Catalog;
using VCC.Contracts.Common;
using VCC.Contracts.Identity;

namespace VCC.Api.Controllers;

[ApiController, Route("api/catalog/products")]
public class ProductsController(IDispatcher bus) : ControllerBase
{
    [HttpGet, AllowAnonymous]
    public Task<PagedResult<ProductDto>> List([FromQuery] ProductQuery q, CancellationToken ct)
    {
        if (q.IncludeInactive && !(User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Manager))) q.IncludeInactive = false;
        return bus.Query(new ListProductsQuery(q), ct);
    }

    [HttpGet("categories"), AllowAnonymous]
    public Task<List<string>> Categories(CancellationToken ct) => bus.Query(new ListCategoriesQuery(), ct);

    [HttpGet("by-slug/{slug}"), AllowAnonymous]
    public Task<ProductDto> BySlug(string slug, CancellationToken ct) => bus.Query(new GetProductBySlugQuery(slug), ct);

    [HttpGet("{id}"), Authorize(Roles = Roles.Staff)]
    public Task<ProductDto> ById(string id, CancellationToken ct) => bus.Query(new GetProductByIdQuery(id), ct);

    [HttpPost, Authorize(Roles = Roles.AdminOrManager)]
    public Task<ProductDto> Create(ProductDto dto, CancellationToken ct) => bus.Send(new CreateProductCommand(dto), ct);

    [HttpPut("{id}"), Authorize(Roles = Roles.AdminOrManager)]
    public Task<ProductDto> Update(string id, ProductDto dto, CancellationToken ct) => bus.Send(new UpdateProductCommand(id, dto), ct);

    [HttpPatch("{id}/active"), Authorize(Roles = Roles.AdminOrManager)]
    public async Task<IActionResult> SetActive(string id, [FromQuery] bool value, CancellationToken ct)
    { 
        await bus.Send(new SetProductActiveCommand(id, value), ct); return NoContent();
    }

    [HttpDelete("{id}"), Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    { 
        await bus.Send(new DeleteProductCommand(id), ct); return NoContent(); 
    }
}
