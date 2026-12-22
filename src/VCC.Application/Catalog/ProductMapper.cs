using System.Text.Json;
using VCC.Contracts.Catalog;
using VCC.Domain.Catalog;

namespace VCC.Application.Catalog;

public static class ProductMapper
{
    public static ProductDto ToDto(Product p) => new()
    {
        Id = p.Id, Slug = p.Slug, Category = p.Category, TitleVi = p.TitleVi, TitleEn = p.TitleEn,
        SubtitleVi = p.SubtitleVi, SubtitleEn = p.SubtitleEn, BadgeVi = p.BadgeVi, BadgeEn = p.BadgeEn,
        ShortDescVi = p.ShortDescVi, ShortDescEn = p.ShortDescEn, FullDescVi = p.FullDescVi, FullDescEn = p.FullDescEn,
        Images = ParseImages(p.Images), Specs = p.Specs, Moq = p.Moq, ShelfLife = p.ShelfLife,
        Temperature = p.Temperature, Packaging = p.Packaging, IsRetail = p.IsRetail, RetailPrice = p.RetailPrice,
        RetailOriginalPrice = p.RetailOriginalPrice, RetailStock = p.RetailStock, RetailWeight = p.RetailWeight,
        IsActive = p.IsActive, IsFeatured = p.IsFeatured, SortOrder = p.SortOrder, Data = p.Data,
        CreatedAt = p.CreatedAt, UpdatedAt = p.UpdatedAt
    };

    public static void Apply(ProductDto d, Product p)
    {
        p.Slug = d.Slug.Trim(); p.Category = d.Category.Trim();
        p.TitleVi = d.TitleVi; p.TitleEn = d.TitleEn; p.SubtitleVi = d.SubtitleVi; p.SubtitleEn = d.SubtitleEn;
        p.BadgeVi = d.BadgeVi; p.BadgeEn = d.BadgeEn; p.ShortDescVi = d.ShortDescVi ?? ""; p.ShortDescEn = d.ShortDescEn ?? "";
        p.FullDescVi = d.FullDescVi; p.FullDescEn = d.FullDescEn;
        p.Images = JsonSerializer.Serialize(d.Images ?? new());
        p.Specs = string.IsNullOrWhiteSpace(d.Specs) ? null : d.Specs;
        p.Moq = d.Moq; p.ShelfLife = d.ShelfLife; p.Temperature = d.Temperature; p.Packaging = d.Packaging;
        p.IsRetail = d.IsRetail; p.RetailPrice = d.RetailPrice; p.RetailOriginalPrice = d.RetailOriginalPrice;
        p.RetailStock = d.RetailStock; p.RetailWeight = d.RetailWeight;
        p.IsActive = d.IsActive; p.IsFeatured = d.IsFeatured; p.SortOrder = d.SortOrder;
        p.Data = string.IsNullOrWhiteSpace(d.Data) ? null : d.Data;
    }

    private static List<string> ParseImages(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try { return JsonSerializer.Deserialize<List<string>>(json) ?? new(); } catch { return new(); }
    }
}
