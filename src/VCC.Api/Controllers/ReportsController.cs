using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VCC.Contracts.Catalog;
using VCC.Contracts.Identity;
using VCC.Infrastructure.Persistence;

namespace VCC.Api.Controllers;

[ApiController, Route("api/reports"), Authorize(Roles = Roles.Admin)]
public class ReportsController(VccDbContext db) : ControllerBase
{
    [HttpGet("sales")]
    public async Task<ActionResult<List<SalesRow>>> Sales(int year, CancellationToken ct)
    {
        if (year is < 2000 or > 2100) return BadRequest();

        var from = new DateTime(year, 1, 1).AddHours(-7);
        var to = from.AddYears(1);

        var rows = new Dictionary<string, SalesRow>();
        foreach (var p in await db.Products.AsNoTracking().ToListAsync(ct))
        {
            var data = ReadData(p.Data);
            rows[p.Id] = new SalesRow
            {
                ProductId = p.Id,
                Category = p.Category,
                ProductName = p.TitleVi,
                Price = (decimal)(p.RetailPrice ?? 0),
                Stock = p.RetailStock,
                UnitCost = (decimal?)data["unitCost"] ?? 0,
                Expense = Enumerable.Range(1, 4)
                    .Select(q => (decimal?)data[$"expense:{year}-{q}"] ?? 0).ToArray()
            };
        }

        var items = await db.OrderItems.AsNoTracking()
            .Where(i => (i.Order!.Status == "completed" || i.Order.Status == "confirmed")
                        && i.Order.CreatedAt >= from && i.Order.CreatedAt < to)
            .Select(i => new {
                i.ProductId,
                i.ProductTitleVi,
                i.Quantity,
                i.Price,
                i.Order!.Subtotal,
                i.Order.Discount,
                i.Order.CreatedAt
            })
            .ToListAsync(ct);

        foreach (var i in items)
        {
            var key = i.ProductId ?? i.ProductTitleVi;
            if (!rows.TryGetValue(key, out var row))
                rows[key] = row = new SalesRow { Category = "other", ProductName = i.ProductTitleVi };

            var q = (i.CreatedAt.AddHours(7).Month - 1) / 3;
            var factor = i.Subtotal > 0 ? 1 - i.Discount / i.Subtotal : 1;
            row.Quantity[q] += i.Quantity;
            row.Revenue[q] += (decimal)(i.Price * i.Quantity * factor);
        }

        return rows.Values.OrderBy(r => r.Category).ThenBy(r => r.ProductName).ToList();
    }

    [HttpPut("costs")]
    public async Task<ActionResult<bool>> SaveCost(CostRequest r, CancellationToken ct)
    {
        if (r.Quarter is < 1 or > 4 || r.UnitCost < 0 || r.Expense < 0) return BadRequest();

        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == r.ProductId, ct);
        if (product is null) return NotFound();

        var data = ReadData(product.Data);
        data["unitCost"] = r.UnitCost;
        data[$"expense:{r.Year}-{r.Quarter}"] = r.Expense;
        product.Data = data.ToJsonString();
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static JsonObject ReadData(string? json)
    {
        try { return JsonNode.Parse(json ?? "{}") as JsonObject ?? new(); }
        catch (JsonException) { return new(); }
    }
}