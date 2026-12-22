using VCC.Domain.Common;

namespace VCC.Domain.Catalog;

public class Product : IHasCreatedAt, IHasUpdatedAt
{
    public string Id { get; set; } = IdGenerator.NewId();
    public string Slug { get; set; } = "";
    public string Category { get; set; } = "";
    public string TitleVi { get; set; } = "";
    public string TitleEn { get; set; } = "";
    public string? SubtitleVi { get; set; }
    public string? SubtitleEn { get; set; }
    public string? BadgeVi { get; set; }
    public string? BadgeEn { get; set; }
    public string ShortDescVi { get; set; } = "";
    public string ShortDescEn { get; set; } = "";
    public string? FullDescVi { get; set; }
    public string? FullDescEn { get; set; }
    public string? Images { get; set; }   // JSON array
    public string? Specs { get; set; }    // JSON object
    public string? Moq { get; set; }
    public string? ShelfLife { get; set; }
    public string? Temperature { get; set; }
    public string? Packaging { get; set; }
    public bool IsRetail { get; set; }
    public double? RetailPrice { get; set; }
    public double? RetailOriginalPrice { get; set; }
    public int? RetailStock { get; set; } = 100;
    public string? RetailWeight { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsFeatured { get; set; }
    public int SortOrder { get; set; }
    public string? Data { get; set; }     // JSON object
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
