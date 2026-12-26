using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;

namespace VCC.Web.Services;

public static class CostFileParser
{
    public record ParsedCostItem(string ProductName, decimal UnitCost, decimal Expense);

    public static async Task<List<ParsedCostItem>> ParseAsync(Stream fileStream, string fileName, CancellationToken ct = default)
    {
        var mem = new MemoryStream();
        await fileStream.CopyToAsync(mem, ct);
        mem.Position = 0;
        var ext = Path.GetExtension(fileName).ToLowerInvariant();

        return await Task.Run(() =>
        {
            using (mem)
            {
                return ext switch
                {
                    ".xlsx" => ParseExcel(mem, ct),
                    ".docx" => ParseWord(mem, ct),
                    ".pdf" => ParsePdf(mem, ct),
                    _ => throw new InvalidOperationException("Chỉ hỗ trợ file .docx, .xlsx và .pdf")
                };
            }
        }, ct);
    }

    private static List<ParsedCostItem> ParseExcel(Stream stream, CancellationToken ct)
    {
        var results = new List<ParsedCostItem>();
        using var doc = SpreadsheetDocument.Open(stream, false);
        var wbPart = doc.WorkbookPart;
        if (wbPart?.Workbook == null) return results;

        var shared = new List<string>();
        if (wbPart.SharedStringTablePart != null)
        {
            using var sst = OpenXmlReader.Create(wbPart.SharedStringTablePart);
            while (sst.Read())
            {
                if (sst.ElementType == typeof(SharedStringItem) && sst.IsStartElement)
                    shared.Add(((SharedStringItem)sst.LoadCurrentElement()!).InnerText.Trim());
            }
        }

        var sheet = wbPart.Workbook.Descendants<Sheet>().FirstOrDefault();
        if (sheet?.Id?.Value == null) return results;

        using var reader = OpenXmlReader.Create((WorksheetPart)wbPart.GetPartById(sheet.Id.Value));
        var rowCount = 0;
        while (reader.Read())
        {
            if (reader.ElementType != typeof(Row) || !reader.IsStartElement) continue;
            ct.ThrowIfCancellationRequested();
            if (++rowCount > 3000) break;

            var row = (Row)reader.LoadCurrentElement()!;
            var cells = row.Elements<Cell>()
                .Select(c => GetCellText(c, shared))
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .ToList();

            if (TryExtractRow(cells, out var item)) results.Add(item);
        }
        return results;
    }

    private static string GetCellText(Cell cell, List<string> shared)
    {
        var val = (cell.CellValue?.InnerText ?? cell.InnerText).Trim();
        var type = cell.DataType?.Value;

        if (type == CellValues.SharedString)
            return int.TryParse(val, out var i) && i >= 0 && i < shared.Count ? shared[i] : "";

        // Ô số: làm tròn về đồng để "12.500" (12 phẩy 5) không bị hiểu thành 12500
        if ((type == null || type == CellValues.Number) &&
            decimal.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
            return Math.Round(n, 0).ToString("0", CultureInfo.InvariantCulture);

        return val;
    }

    private static List<ParsedCostItem> ParseWord(Stream stream, CancellationToken ct)
    {
        var results = new List<ParsedCostItem>();
        using var doc = WordprocessingDocument.Open(stream, false);
        var body = doc.MainDocumentPart?.Document?.Body;
        if (body == null) return results;

        foreach (var table in body.Elements<DocumentFormat.OpenXml.Wordprocessing.Table>())
        {
            foreach (var tr in table.Elements<TableRow>())
            {
                ct.ThrowIfCancellationRequested();
                var cells = tr.Elements<TableCell>()
                    .Select(tc => tc.InnerText.Trim())
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .ToList();

                if (TryExtractRow(cells, out var item)) results.Add(item);
            }
        }

        if (results.Count == 0)
        {
            foreach (var p in body.Elements<Paragraph>())
            {
                ct.ThrowIfCancellationRequested();
                if (TryExtractFromLine(p.InnerText, out var item)) results.Add(item);
            }
        }
        return results;
    }

    private static List<ParsedCostItem> ParsePdf(Stream stream, CancellationToken ct)
    {
        var results = new List<ParsedCostItem>();
        using var pdf = PdfDocument.Open(stream);

        foreach (var page in pdf.GetPages().Take(30))
        {
            ct.ThrowIfCancellationRequested();
            var lines = page.GetWords()
                .GroupBy(w => Math.Round(w.BoundingBox.Bottom / 5.0))
                .OrderByDescending(g => g.Key);

            foreach (var line in lines)
            {
                var text = string.Join(" ", line.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text));
                if (TryExtractFromLine(text, out var item)) results.Add(item);
            }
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