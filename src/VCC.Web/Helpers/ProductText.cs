using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

public static class ProductText
{
    private static readonly NumberFormatInfo VndFormat =
        new() { NumberGroupSeparator = ".", NumberDecimalSeparator = "," };

    public static string Vnd(IFormattable amount) => amount.ToString("N0", VndFormat) + " VNĐ";

    public static string Weight(string? raw) =>
        Regex.Replace(raw?.Trim() ?? "", @"^(Túi|Pack)\s+", "", RegexOptions.IgnoreCase);

    public static string WithWeight(string title, string? weight, string? fallback = null)
    {
        var w = Weight(string.IsNullOrWhiteSpace(weight) ? fallback : weight);
        if (w.Length == 0) return title;

        // Không nối thêm nếu tên đã có sẵn số gam
        var pattern = @"(?<![\d.,])"
            + string.Join(@"\s*", w.Where(c => !char.IsWhiteSpace(c)).Select(c => Regex.Escape(c.ToString())))
            + @"(?![\p{L}\d])";

        return Regex.IsMatch(title, pattern, RegexOptions.IgnoreCase) ? title : $"{title} {w}";
    }
}