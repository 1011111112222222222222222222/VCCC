namespace VCC.Contracts.Catalog;

public class ProductDto
{
    public string Id { get; set; } = "";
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
    public List<string> Images { get; set; } = new();
    /// <summary>JSON object (options, packaging, certifications...)</summary>
    public string? Specs { get; set; }
    public string? Moq { get; set; }
    public string? ShelfLife { get; set; }
    public string? Temperature { get; set; }
    public string? Packaging { get; set; }
    public bool IsRetail { get; set; }
    public double? RetailPrice { get; set; }
    public double? RetailOriginalPrice { get; set; }
    public int? RetailStock { get; set; }
    public string? RetailWeight { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsFeatured { get; set; }
    public int SortOrder { get; set; }
    public string? Data { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public string Title(string lang) => lang == "en" ? TitleEn : TitleVi;
    public string ShortDesc(string lang) => lang == "en" ? ShortDescEn : ShortDescVi;
    public string? Badge(string lang) => lang == "en" ? BadgeEn : BadgeVi;
}

public class ProductQuery
{
    public string? Category { get; set; }
    public string? Search { get; set; }
    public bool? IsRetail { get; set; }
    public bool? Featured { get; set; }
    public bool IncludeInactive { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 24;
}

public class ProductOptionDto
{
    public string Label { get; set; } = "";
    public double Price { get; set; }
    public string? Weight { get; set; }
    public double OriginalPrice { get; set; }
}
