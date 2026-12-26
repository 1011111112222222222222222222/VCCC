$root       = "D:\VCC.Solution.v2"
$webProjDir = "$root\src\VCC.Web"
$csproj     = "$webProjDir\VCC.Web.csproj"
$utf8NoBom  = New-Object System.Text.UTF8Encoding $false

if (-not (Test-Path $csproj)) {
    Write-Host "Không tìm thấy $csproj" -ForegroundColor Red
    exit 1
}

Write-Host "=== 1. CÀI THƯ VIỆN ĐỌC PDF / WORD / EXCEL ===" -ForegroundColor Cyan
foreach ($pkg in @("PdfPig", "DocumentFormat.OpenXml")) {
    if (Select-String -Path $csproj -Pattern "Include=`"$pkg`"" -Quiet) {
        Write-Host "  Đã có sẵn gói $pkg" -ForegroundColor Yellow
    } else {
        dotnet add $csproj package $pkg
        if ($LASTEXITCODE -ne 0) {
            Write-Host "Lỗi cài gói $pkg" -ForegroundColor Red
            exit 1
        }
    }
}

Write-Host "`n=== 2. TẠO CostFileParser.cs ===" -ForegroundColor Cyan
$servicesDir = "$webProjDir\Services"
if (-not (Test-Path $servicesDir)) {
    New-Item -ItemType Directory -Path $servicesDir -Force | Out-Null
}

$parserCode = @'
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
'@

[System.IO.File]::WriteAllText("$servicesDir\CostFileParser.cs", $parserCode, $utf8NoBom)
Write-Host "  OK: $servicesDir\CostFileParser.cs" -ForegroundColor Green

Write-Host "`n=== 3. CẬP NHẬT CostInput.razor ===" -ForegroundColor Cyan
$costRazorPath = "$webProjDir\Components\Pages\CostInput.razor"

# Sao lưu file cũ ra thư mục TEMP trước khi ghi đè
if (Test-Path $costRazorPath) {
    $backup = Join-Path $env:TEMP ("CostInput_{0}.razor.bak" -f (Get-Date -Format "yyyyMMdd_HHmmss"))
    Copy-Item $costRazorPath $backup
    Write-Host "  Bản cũ đã sao lưu tại: $backup" -ForegroundColor Yellow
}

$razorCode = @'
@page "/admin/costs"
@layout AdminLayout
@using System.Globalization
@using VCC.Contracts.Catalog
@using VCC.Web.Services
@implements IDisposable
@inject CatalogApi Api
@inject AuthSession Session

@if (Session.Role == Roles.Admin)
{
    <div style="padding:24px">
        <h1>Nhập giá vốn và chi phí</h1>

        <div style="display:flex; flex-wrap:wrap; align-items:center; gap:10px; margin-bottom:14px;">
            <select @bind="_quarter">
                @for (var q = 1; q <= 4; q++)
                {
                    <option value="@q">Quý @q</option>
                }
            </select>
            <input type="number" @bind="_year" style="width:90px" />
            <button type="button" @onclick="LoadAsync" disabled="@_isBusy">Tải danh sách</button>

            <label style="display:inline-flex; align-items:center; gap:6px; background:#0f4c81; color:#fff; padding:5px 12px; border-radius:4px; cursor:pointer; font-size:13.5px; font-weight:600;">
                <span>📄 Nhập từ Word / Excel / PDF</span>
                <InputFile OnChange="OnFileSelectedAsync" accept=".docx,.xlsx,.pdf" style="display:none" />
            </label>

            @if (_dirtyIds.Count > 0)
            {
                <button type="button" @onclick="SaveAllDirtyAsync" disabled="@_isBusy"
                        style="background:#16a34a; color:#fff; border:none; padding:6px 14px; border-radius:4px; cursor:pointer; font-weight:600;">
                    💾 Lưu tất cả (@_dirtyIds.Count dòng đã sửa)
                </button>
            }

            <a href="/admin/revenue">Xem báo cáo</a>
        </div>

        @if (!string.IsNullOrWhiteSpace(_message))
        {
            <p>@_message</p>
        }

        <table style="width:100%; border-collapse:collapse;">
            <thead>
                <tr>
                    <th style="text-align:left; padding:6px;">Sản phẩm</th>
                    <th style="text-align:left; padding:6px;">Giá vốn / 1 SP</th>
                    <th style="text-align:left; padding:6px;">Chi phí quý</th>
                    <th></th>
                </tr>
            </thead>
            <tbody>
                @foreach (var r in _rows)
                {
                    var isDirty = _dirtyIds.Contains(r.ProductId);
                    <tr @key="r.ProductId" style="@(isDirty ? "background:#fef9c3; color:#111;" : "")">
                        <td style="padding:6px;">@r.ProductName</td>
                        <td style="padding:6px;">
                            <input type="number" min="0" value="@r.UnitCost.ToString(CultureInfo.InvariantCulture)"
                                   @onchange="e => OnUnitCostChanged(r, e.Value)" />
                        </td>
                        <td style="padding:6px;">
                            <input type="number" min="0" value="@r.Expense[_loaded].ToString(CultureInfo.InvariantCulture)"
                                   @onchange="e => OnExpenseChanged(r, e.Value)" />
                        </td>
                        <td style="padding:6px;">
                            @if (isDirty)
                            {
                                <button type="button" @onclick="() => SaveAsync(r)" disabled="@_isBusy">Lưu</button>
                            }
                        </td>
                    </tr>
                }
            </tbody>
        </table>
    </div>
}

@code {
    private int _year = DateTime.Today.Year;
    private int _quarter = (DateTime.Today.Month - 1) / 3 + 1;
    private int _loaded, _loadedYear;
    private string? _message;
    private bool _isBusy;
    private List<SalesRow> _rows = new();
    private HashSet<string> _dirtyIds = new();

    protected override async Task OnInitializedAsync()
    {
        Session.Changed += Refresh;
        if (Session.Role == Roles.Admin)
        {
            await LoadAsync();
        }
    }

    private async Task LoadAsync()
    {
        var result = await Api.SalesReportAsync(_year);
        _loaded = _quarter - 1;
        _loadedYear = _year;
        _rows = result.Data?.Where(r => r.ProductId != "").ToList() ?? new();
        _dirtyIds.Clear();
        _message = result.Ok ? null : result.Error;
    }

    private void OnUnitCostChanged(SalesRow r, object? val)
    {
        if (decimal.TryParse(val?.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var num) && num >= 0)
        {
            r.UnitCost = num;
            _dirtyIds.Add(r.ProductId);
        }
    }

    private void OnExpenseChanged(SalesRow r, object? val)
    {
        if (decimal.TryParse(val?.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var num) && num >= 0)
        {
            r.Expense[_loaded] = num;
            _dirtyIds.Add(r.ProductId);
        }
    }

    private async Task OnFileSelectedAsync(InputFileChangeEventArgs e)
    {
        var file = e.File;
        if (file == null) return;
        if (_rows.Count == 0)
        {
            await LoadAsync();
        }

        _isBusy = true;
        _message = $"Đang đọc dữ liệu từ file {file.Name}...";
        StateHasChanged();

        try
        {
            await using var stream = file.OpenReadStream(maxAllowedSize: 10 * 1024 * 1024);
            var parsedItems = await CostFileParser.ParseAsync(stream, file.Name);
            if (parsedItems.Count == 0)
            {
                _message = $"Không tìm thấy dòng giá vốn hợp lệ trong '{file.Name}'. File cần có cột Tên sản phẩm và cột Giá vốn.";
                return;
            }

            var rowLookup = _rows
                .GroupBy(r => CostFileParser.NormalizeName(r.ProductName))
                .ToDictionary(g => g.Key, g => g.ToList());

            int matched = 0;
            var skipped = new List<string>();

            foreach (var item in parsedItems)
            {
                var normKey = CostFileParser.NormalizeName(item.ProductName);
                if (string.IsNullOrEmpty(normKey)) continue;

                // Ưu tiên trùng tên chính xác; khớp một phần chỉ nhận khi có đúng 1 sản phẩm
                if (!rowLookup.TryGetValue(normKey, out var candidates))
                {
                    candidates = _rows.Where(r =>
                    {
                        var rNorm = CostFileParser.NormalizeName(r.ProductName);
                        return rNorm.Length > 0 && (rNorm.Contains(normKey) || normKey.Contains(rNorm));
                    }).ToList();
                }

                if (candidates.Count != 1)
                {
                    skipped.Add(item.ProductName);
                    continue;
                }

                var target = candidates[0];
                target.UnitCost = item.UnitCost;
                if (item.Expense > 0)
                {
                    target.Expense[_loaded] = item.Expense;
                }
                _dirtyIds.Add(target.ProductId);
                matched++;
            }

            _message = matched > 0
                ? $"Đọc {parsedItems.Count} dòng từ '{file.Name}', khớp {matched} dòng. Kiểm tra các dòng tô vàng rồi bấm 'Lưu tất cả'."
                : $"Đọc được {parsedItems.Count} dòng nhưng không khớp sản phẩm nào.";

            if (skipped.Count > 0)
            {
                _message += $" Bỏ qua: {string.Join(", ", skipped.Take(10))}" + (skipped.Count > 10 ? "..." : "");
            }
        }
        catch (Exception ex)
        {
            _message = $"Lỗi đọc file: {ex.Message}";
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task SaveAsync(SalesRow r)
    {
        _isBusy = true;
        try
        {
            var result = await Api.SaveCostAsync(
                new CostRequest(r.ProductId, _loadedYear, _loaded + 1, r.UnitCost, r.Expense[_loaded]));
            if (result.Ok)
            {
                _dirtyIds.Remove(r.ProductId);
                _message = $"Đã lưu: {r.ProductName}";
            }
            else
            {
                _message = result.Error;
            }
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task SaveAllDirtyAsync()
    {
        if (_dirtyIds.Count == 0) return;
        _isBusy = true;
        int savedCount = 0;
        string? lastError = null;
        try
        {
            var toSave = _rows.Where(r => _dirtyIds.Contains(r.ProductId)).ToList();
            foreach (var r in toSave)
            {
                var result = await Api.SaveCostAsync(
                    new CostRequest(r.ProductId, _loadedYear, _loaded + 1, r.UnitCost, r.Expense[_loaded]));
                if (result.Ok)
                {
                    _dirtyIds.Remove(r.ProductId);
                    savedCount++;
                }
                else
                {
                    lastError = result.Error;
                }
            }
            _message = lastError == null
                ? $"Đã lưu thành công {savedCount} sản phẩm!"
                : $"Đã lưu {savedCount} sản phẩm. Có lỗi: {lastError}";
        }
        finally
        {
            _isBusy = false;
        }
    }

    private void Refresh() => _ = InvokeAsync(StateHasChanged);

    public void Dispose() => Session.Changed -= Refresh;
}
'@

[System.IO.File]::WriteAllText($costRazorPath, $razorCode, $utf8NoBom)
Write-Host "  OK: $costRazorPath" -ForegroundColor Green

Write-Host "`n=== 4. BUILD KIỂM TRA ===" -ForegroundColor Cyan
Set-Location $root
dotnet build $csproj --configuration Release
if ($LASTEXITCODE -ne 0) {
    Write-Host "`nLỖI BUILD! Chưa push Git. Hãy xem lỗi ở trên." -ForegroundColor Red
    exit 1
}

Write-Host "`n=== 5. PUSH LÊN GITHUB ===" -ForegroundColor Cyan
$branch = (git rev-parse --abbrev-ref HEAD).Trim()
Write-Host "Nhánh đang dùng: $branch" -ForegroundColor Yellow

$files = @(
    "src/VCC.Web/VCC.Web.csproj",
    "src/VCC.Web/Services/CostFileParser.cs",
    "src/VCC.Web/Components/Pages/CostInput.razor"
)
if (Test-Path "$root\Directory.Packages.props") { $files += "Directory.Packages.props" }

git add -- $files
git commit -m "Add import unit cost and quarterly expense from Word, Excel, PDF" -- $files
if ($LASTEXITCODE -ne 0) {
    Write-Host "Không có thay đổi mới để commit (hoặc commit lỗi)." -ForegroundColor Yellow
}

git push origin $branch
if ($LASTEXITCODE -eq 0) {
    Write-Host "`nHOÀN TẤT! Đã push nhánh '$branch'. Kiểm tra Render xem deploy có chạy không." -ForegroundColor Green
} else {
    Write-Host "`nLỗi git push. Thử: git pull --rebase origin $branch rồi push lại." -ForegroundColor Red
}

