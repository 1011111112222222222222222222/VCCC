using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace VCC.Web.Services;

// Phân tích các dòng chữ đã được trình duyệt đọc ra (xem wwwroot/js/cost-import.js)
public static class CostFileParser
{
    public record ParsedCostItem(string ProductName, decimal UnitCost, decimal Expense);

    public static List<ParsedCostItem> FromRows(IEnumerable<string[]> rows)
    {
        var results = new List<ParsedCostItem>();
        foreach (var row in rows)
        {
            ParsedCostItem item;
            var ok = row.Length >= 2
                ? TryExtractRow(row.ToList(), out item)
                : TryExtractFromLine(row.FirstOrDefault() ?? "", out item);
            if (ok) results.Add(item);
        }
        return results;
    }

    // Thứ tự cột: [STT] | Tên sản phẩm | Giá vốn | Chi phí
    private static bool TryExtractRow(List<string> cells, out ParsedCostItem item)
    {
        item = default!;
        var nameIndex = -1;

        for (var i = 0; i < cells.Count; i++)
        {
            var c = cells[i];
            if (c.Length < 3 || TryParseMoney(c, out _)) continue;
            if (Regex.IsMatch(c, @"^(stt|sản phẩm|san pham|giá vốn|chi phí|tên|mã sp)", RegexOptions.IgnoreCase)) continue;
            if (nameIndex < 0 || c.Length > cells[nameIndex].Length) nameIndex = i;
        }
        if (nameIndex < 0) return false;

        // Chỉ lấy số nằm SAU tên, tránh nhầm cột STT là giá vốn
        var numbers = new List<decimal>();
        foreach (var c in cells.Skip(nameIndex + 1))
            if (TryParseMoney(c, out var n)) numbers.Add(n);

        if (numbers.Count == 0) return false;
        item = new ParsedCostItem(cells[nameIndex], numbers[0], numbers.Count >= 2 ? numbers[1] : 0m);
        return true;
    }

    private static bool TryExtractFromLine(string line, out ParsedCostItem item)
    {
        item = default!;
        line = line.Trim();
        if (line.Length == 0) return false;

        var parts = Regex.Split(line, @"\t|\||;|\s{2,}")
            .Select(p => p.Trim())
            .Where(p => p.Length > 0)
            .ToList();
        if (parts.Count >= 2 && TryExtractRow(parts, out item)) return true;

        line = Regex.Replace(line, @"^\d{1,4}[.)]?\s+", "");
        const string money = @"(\d{1,3}(?:[.,]\d{3})+|\d{4,}|0)(?:\s*(?:đ|vnđ|vnd))?";
        var m = Regex.Match(line, $@"^(.+?)\s+{money}(?:\s+{money})?$", RegexOptions.IgnoreCase);
        if (!m.Success || m.Groups[1].Value.Trim().Length < 3) return false;
        if (!TryParseMoney(m.Groups[2].Value, out var cost)) return false;

        var expense = 0m;
        if (m.Groups[3].Success) TryParseMoney(m.Groups[3].Value, out expense);
        item = new ParsedCostItem(m.Groups[1].Value.Trim(), cost, expense);
        return true;
    }

    private static bool TryParseMoney(string raw, out decimal value)
    {
        value = 0m;
        var s = Regex.Replace(raw, @"(vnđ|vnd|đ|\s)", "", RegexOptions.IgnoreCase);
        if (s.Length == 0) return false;

        s = Regex.IsMatch(s, @"^\d{1,3}([.,]\d{3})+$")
            ? s.Replace(".", "").Replace(",", "")
            : s.Replace(",", "");

        return decimal.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
    }

    public static string NormalizeName(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        var formD = input.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        foreach (var ch in formD)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        var plain = sb.ToString().Normalize(NormalizationForm.FormC).Replace('đ', 'd');
        return Regex.Replace(plain, @"[^a-z0-9]+", " ").Trim();
    }
}