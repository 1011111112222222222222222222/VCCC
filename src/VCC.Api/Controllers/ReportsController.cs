using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using VCC.Contracts.Catalog;
using VCC.Contracts.Identity;
using VCC.Infrastructure.Persistence;

namespace VCC.Api.Controllers;

[ApiController, Route("api/reports"), Authorize(Roles = Roles.Admin)]
public class ReportsController(VccDbContext db, IMemoryCache cache) : ControllerBase
{
    [HttpGet("sales")]
    public async Task<ActionResult<List<SalesRow>>> Sales(int year, CancellationToken ct)
    {
        if (year is < 2000 or > 2100) return BadRequest();

        var cacheKey = $"vcc_sales_report_{year}";
        if (cache.TryGetValue(cacheKey, out List<SalesRow>? cached) && cached is not null)
        {
            return cached;
        }

        var from = new DateTime(year, 1, 1).AddHours(-7);
        var to = from.AddYears(1);

        // 1. Chỉ lấy các cột cần thiết của Products bằng AsNoTracking (tối ưu RAM)
        var products = await db.Products.AsNoTracking()
            .Select(p => new { p.Id, p.Category, p.TitleVi, p.RetailPrice, p.RetailStock, p.Data })
            .ToListAsync(ct);

        var rows = new Dictionary<string, SalesRow>(products.Count);
        foreach (var p in products)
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

        // 2. Đẩy toàn bộ phép tính SUM và GROUP BY xuống SQL Server — chịu tải hàng triệu bản ghi OrderItems
        var aggregated = await db.OrderItems.AsNoTracking()
            .Where(i => (i.Order!.Status == "completed" || i.Order.Status == "confirmed")
                        && i.Order.CreatedAt >= from && i.Order.CreatedAt < to)
            .GroupBy(i => new
            {
                i.ProductId,
                i.ProductTitleVi,
                Quarter = (i.Order!.CreatedAt.AddHours(7).Month - 1) / 3
            })
            .Select(g => new
            {
                g.Key.ProductId,
                g.Key.ProductTitleVi,
                g.Key.Quarter,
                TotalQty = g.Sum(x => x.Quantity),
                TotalRev = g.Sum(x => (decimal)x.Price * x.Quantity *
                    (x.Order!.Subtotal > 0 ? (1m - (decimal)x.Order.Discount / (decimal)x.Order.Subtotal) : 1m))
            })
            .ToListAsync(ct);

        foreach (var item in aggregated)
        {
            var key = item.ProductId ?? item.ProductTitleVi;
            if (!rows.TryGetValue(key, out var row))
            {
                rows[key] = row = new SalesRow
                {
                    ProductId = item.ProductId ?? "",
                    Category = "other",
                    ProductName = item.ProductTitleVi
                };
            }

            if (item.Quarter is >= 0 and <= 3)
            {
                row.Quantity[item.Quarter] += item.TotalQty;
                row.Revenue[item.Quarter] += item.TotalRev;
            }
        }

        var result = rows.Values.OrderBy(r => r.Category).ThenBy(r => r.ProductName).ToList();

        // Lưu cache 60 giây để mở báo cáo tức thì (0ms)
        cache.Set(cacheKey, result, TimeSpan.FromSeconds(60));
        return result;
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

        // Xóa cache của năm vừa cập nhật chi phí để báo cáo lấy số liệu mới ngay
        cache.Remove($"vcc_sales_report_{r.Year}");
        return true;
    }

    private static JsonObject ReadData(string? json)
    {
        try { return JsonNode.Parse(json ?? "{}") as JsonObject ?? new(); }
        catch (JsonException) { return new(); }
    }
}
