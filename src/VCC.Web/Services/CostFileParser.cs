using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using UglyToad.PdfPig;
using S = DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace VCC.Web.Services;

public static class CostFileParser
{
    public record ParsedCostItem(string ProductName, decimal UnitCost, decimal Expense);

    public static async Task<List<ParsedCostItem>> ParseAsync(Stream fileStream, string fileName)
    {
        using var ms = new MemoryStream();
        await fileStream.CopyToAsync(ms);
        ms.Position = 0;

        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext switch
        {
            ".xlsx" => ParseExcel(ms),
            ".docx" => ParseWord(ms),
            ".pdf" => ParsePdf(ms),
            _ => throw new InvalidOperationException("Chỉ hỗ trợ .docx, .xlsx và .pdf")
        };
    }

    private static List<ParsedCostItem> ParseExcel(Stream stream)
    {
        var results = new List<ParsedCostItem>();
        using var doc = SpreadsheetDocument.Open(stream, false);
        var wbPart = doc.WorkbookPart;
        if (wbPart?.Workbook == null) return results;

        var sharedStrings = wbPart.SharedStringTablePart?.SharedStringTable;
        var sheet = wbPart.Workbook.Descendants<S.Sheet>().FirstOrDefault();
        if (sheet?.Id?.Value == null) return results;

        var wsPart = (WorksheetPart)wbPart.GetPartById(sheet.Id.Value);
        if (wsPart.Worksheet == null) return results;

        foreach (var row in wsPart.Worksheet.Descendants<S.Row>())
        {
            var cells = row.Elements<S.Cell>()
                .Select(c => GetCellText(c, sharedStrings))
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .ToList();

            if (cells.Count >= 2 && TryExtractRow(cells, out var item))
                results.Add(item);
        }
        return results;
    }

    private static string GetCellText(S.Cell cell, S.SharedStringTable? sst)
    {
        var val = cell.CellValue?.InnerText ?? cell.InnerText;
        if (cell.DataType != null && cell.DataType.Value == S.CellValues.SharedString
            && int.TryParse(val, out var idx) && sst != null)
        {
            return sst.ElementAt(idx).InnerText.Trim();
        }
        return val.Trim();
    }

    private static List<ParsedCostItem> ParseWord(Stream stream)
    {
        var results = new List<ParsedCostItem>();
        using var doc = WordprocessingDocument.Open(stream, false);
        var body = doc.MainDocumentPart?.Document?.Body;
        if (body == null) return results;

        foreach (var table in body.Elements<W.Table>())
        {
            foreach (var tr in table.Elements<W.TableRow>())
            {
                var cells = tr.Elements<W.TableCell>()
                    .Select(tc => tc.InnerText.Trim())
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .ToList();

                if (cells.Count >= 2 && TryExtractRow(cells, out var item))
                    results.Add(item);
            }
        }

        if (results.Count == 0)
        {
            foreach (var p in body.Elements<W.Paragraph>())
            {
                if (TryExtractFromLine(p.InnerText, out var item))
                    results.Add(item);
            }
        }
        return results;
    }

    private static List<ParsedCostItem> ParsePdf(Stream stream)
    {
        var results = new List<ParsedCostItem>();
        using var pdf = PdfDocument.Open(stream);

        foreach (var page in pdf.GetPages())
        {
            var lineGroups = page.GetWords()
                .GroupBy(w => Math.Round(w.BoundingBox.Bottom / 5.0) * 5.0)
                .OrderByDescending(g => g.Key);

            foreach (var group in lineGroups)
            {
                var lineText = string.Join(" ", group.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text));
                if (TryExtractFromLine(lineText, out var item))
                    results.Add(item);
            }
        }
        return results;
    }

    private static bool TryExtractRow(List<string> cells, out ParsedCostItem item)
    {
        item = default!;
        string? name = null;
        var nameIndex = -1;

        for (var i = 0; i < cells.Count; i++)
        {
            var c = cells[i];
            if (TryParseMoney(c, out _) || c.Length < 3) continue;
            if (Regex.IsMatch(c, @"^(stt|sản phẩm|san pham|giá vốn|chi phí|tên)", RegexOptions.IgnoreCase)) continue;
            if (name == null || c.Length > name.Length)
            {
                name = c;
                nameIndex = i;
            }
        }
        if (name == null) return false;

        // Chỉ lấy số đứng SAU tên sản phẩm, để không nhầm cột STT thành giá vốn
        var numbers = new List<decimal>();
        foreach (var c in cells.Skip(nameIndex + 1))
        {
            if (TryParseMoney(c, out var num)) numbers.Add(num);
        }
        if (numbers.Count == 0) return false;

        item = new ParsedCostItem(name, numbers[0], numbers.Count >= 2 ? numbers[1] : 0m);
        return true;
    }

    private static bool TryExtractFromLine(string line, out ParsedCostItem item)
    {
        item = default!;
        if (string.IsNullOrWhiteSpace(line)) return false;

        var parts = Regex.Split(line.Trim(), @"\t|\||;|\s{2,}")
            .Select(p => p.Trim())
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .ToList();

        if (parts.Count >= 2 && TryExtractRow(parts, out item))
            return true;

        var match = Regex.Match(line.Trim(),
            @"^(.+?)\s+([\d\.,]+)(?:\s*(?:đ|vnđ|vnd))?(?:\s+([\d\.,]+)(?:\s*(?:đ|vnđ|vnd))?)?$",
            RegexOptions.IgnoreCase);
        if (!match.Success) return false;

        var name = match.Groups[1].Value.Trim();
        if (name.Length < 3 || !TryParseMoney(match.Groups[2].Value, out var n1)) return false;

        var n2 = 0m;
        if (match.Groups[3].Success) TryParseMoney(match.Groups[3].Value, out n2);

        item = new ParsedCostItem(name, n1, n2);
        return true;
    }

    private static bool TryParseMoney(string raw, out decimal value)
    {
        value = 0m;
        var cleaned = Regex.Replace(raw, @"(vnđ|vnd|đ|\s)", "", RegexOptions.IgnoreCase).Trim();
        if (string.IsNullOrWhiteSpace(cleaned)) return false;

        cleaned = Regex.IsMatch(cleaned, @"^\d{1,3}([.,]\d{3})+$")
            ? cleaned.Replace(".", "").Replace(",", "")
            : cleaned.Replace(",", "");

        return decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out value) && value >= 0;
    }

    public static string NormalizeName(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        var normalized = input.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        }
        var noDiacritics = sb.ToString().Normalize(NormalizationForm.FormC).Replace('đ', 'd');
        return Regex.Replace(noDiacritics, @"[^a-z0-9]+", " ").Trim();
    }
}