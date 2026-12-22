using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VCC.Application.Common;
using VCC.Contracts.Catalog;
using VCC.Domain.Catalog;
using VCC.Domain.Common;

namespace VCC.Application.Catalog;

internal static class ProductValidation
{
    public static void Validate(ProductDto d)
    {
        if (string.IsNullOrWhiteSpace(d.Slug)) throw AppException.BadRequest("Slug là bắt buộc.");
        if (string.IsNullOrWhiteSpace(d.Category)) throw AppException.BadRequest("Danh mục là bắt buộc.");
        if (string.IsNullOrWhiteSpace(d.TitleVi) || string.IsNullOrWhiteSpace(d.TitleEn)) throw AppException.BadRequest("Tên sản phẩm (VI/EN) là bắt buộc.");
        foreach (var (name, json) in new[] { ("Specs", d.Specs), ("Data", d.Data) })
        {
            if (string.IsNullOrWhiteSpace(json)) continue;
            try { JsonDocument.Parse(json); } catch (JsonException) { throw AppException.BadRequest($"{name} không phải JSON hợp lệ."); }
        }
    }
}

public record CreateProductCommand(ProductDto Product) : ICommand<ProductDto>;

public class CreateProductHandler(IWriteDbContext db) : ICommandHandler<CreateProductCommand, ProductDto>
{
    public async Task<ProductDto> Handle(CreateProductCommand c, CancellationToken ct)
    {
        var dto = c.Product;
        ProductValidation.Validate(dto);
        if (await db.Products.AnyAsync(p => p.Slug == dto.Slug, ct)) throw AppException.Conflict("Slug đã tồn tại.");
        var p = new Product { Id = string.IsNullOrWhiteSpace(dto.Id) ? IdGenerator.NewId() : dto.Id.Trim() };
        if (await db.Products.AnyAsync(x => x.Id == p.Id, ct)) throw AppException.Conflict("Mã sản phẩm đã tồn tại.");
        ProductMapper.Apply(dto, p);
        db.Products.Add(p);
        await db.SaveChangesAsync(ct);
        return ProductMapper.ToDto(p);
    }
}

public record UpdateProductCommand(string Id, ProductDto Product) : ICommand<ProductDto>;

public class UpdateProductHandler(IWriteDbContext db) : ICommandHandler<UpdateProductCommand, ProductDto>
{
    public async Task<ProductDto> Handle(UpdateProductCommand c, CancellationToken ct)
    {
        ProductValidation.Validate(c.Product);
        var p = await db.Products.FirstOrDefaultAsync(x => x.Id == c.Id, ct) ?? throw AppException.NotFound("Không tìm thấy sản phẩm.");
        if (await db.Products.AnyAsync(x => x.Slug == c.Product.Slug && x.Id != c.Id, ct)) throw AppException.Conflict("Slug đã tồn tại.");
        ProductMapper.Apply(c.Product, p);
        await db.SaveChangesAsync(ct);
        return ProductMapper.ToDto(p);
    }
}

public record DeleteProductCommand(string Id) : ICommand<Unit>;

public class DeleteProductHandler(IWriteDbContext db) : ICommandHandler<DeleteProductCommand, Unit>
{
    public async Task<Unit> Handle(DeleteProductCommand c, CancellationToken ct)
    {
        var p = await db.Products.FirstOrDefaultAsync(x => x.Id == c.Id, ct) ?? throw AppException.NotFound("Không tìm thấy sản phẩm.");
        db.Products.Remove(p); // order_items.productId -> SET NULL
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public record SetProductActiveCommand(string Id, bool Active) : ICommand<Unit>;

public class SetProductActiveHandler(IWriteDbContext db) : ICommandHandler<SetProductActiveCommand, Unit>
{
    public async Task<Unit> Handle(SetProductActiveCommand c, CancellationToken ct)
    {
        var p = await db.Products.FirstOrDefaultAsync(x => x.Id == c.Id, ct) ?? throw AppException.NotFound("Không tìm thấy sản phẩm.");
        p.IsActive = c.Active;
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
