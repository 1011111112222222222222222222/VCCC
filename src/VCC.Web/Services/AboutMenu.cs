using System.Globalization;
using System.Text;
using System.Text.Json;

namespace VCC.Web.Services;

public sealed class AboutItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string NameVi { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string Slug { get; set; } = "";
    public string Link { get; set; } = "";
    public string HtmlVi { get; set; } = "";
    public string HtmlEn { get; set; } = "";
    public bool Visible { get; set; } = true;

    public static bool Has(string? html) => !string.IsNullOrWhiteSpace(html) && html != "<p></p>";

    // Chua co bai moi thi van dan ve trang cu
    public string Url => !Has(HtmlVi) && !string.IsNullOrWhiteSpace(Link) ? Link : "/ve-chung-toi/" + Slug;
}

public static class AboutMenu
{
    public const string Key = "aboutMenuJson";

    public static List<AboutItem> Parse(string? json)
    {
        if (!string.IsNullOrWhiteSpace(json))
        {
            try { return JsonSerializer.Deserialize<List<AboutItem>>(json) ?? Defaults(); }
            catch (JsonException) { }
        }
        return Defaults();
    }

    private static List<AboutItem> Defaults() => new()
    {
        Make("Sấy Thăng Hoa", "Freeze Drying", "say-thang-hoa"),
        Make("Sấy Giòn", "Crispy Drying", "say-gion"),
        Make("Sấy Dẻo", "Soft Drying", "say-deo"),
        Make("Cấp Đông", "Quick Freezing", "cap-dong")
    };

    private static AboutItem Make(string vi, string en, string slug) =>
        new() { Id = slug, NameVi = vi, NameEn = en, Slug = slug, Link = "/about/" + slug };

    public static string Slugify(string text)
    {
        var result = new StringBuilder();
        foreach (var c in text.Trim().ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsAsciiLetterOrDigit(c)) result.Append(c);
            else if (result.Length > 0 && result[^1] != '-') result.Append('-');
        }
        return result.ToString().Trim('-');
    }
}