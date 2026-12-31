using System.Text.Json;

namespace VCC.Web.Modules.Content;

/// <summary>Loads the CMS JSON once per circuit, and pushes new content to every open circuit after a save.</summary>
public class SiteContentState : IDisposable
{
    // Bản nội dung mới nhất, dùng chung cho mọi người truy cập (chỉ là nội dung công khai)
    private static JsonElement? _cache;

    // Kênh báo chung giữa các phiên đang mở trên cùng máy chủ web
    private static event Action<SiteContentState>? Published;

    private readonly ContentApi _api;
    private JsonElement? _root = _cache;
    private Task? _loadTask;
    private bool _loaded;
    public event Action? Changed;

    public SiteContentState(ContentApi api)
    {
        _api = api;
        Published += OnPublished;
    }

    public Task EnsureAsync(bool force = false)
    {
        // Nơi gọi sau dùng chung lần tải đang chạy; tải lỗi thì lần sau thử lại
        if (force || _loadTask is null || (_loadTask.IsCompleted && !_loaded))
            _loadTask = LoadAsync(force);

        // Đã có bản đệm thì hiển thị ngay, bản mới tải ngầm
        return _root is not null && !force ? Task.CompletedTask : _loadTask;
    }

    private async Task LoadAsync(bool publish)
    {
        var success = false;
        try
        {
            var r = await _api.GetAsync();
            if (r.Ok && r.Data is { } d)
            {
                using var doc = JsonDocument.Parse(d.Content);
                _root = _cache = doc.RootElement.Clone();
                _loaded = success = true;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Không tải được nội dung trang: {ex.Message}");
        }

        Changed?.Invoke();

        // force = vừa lưu trong quản trị, báo cho các phiên khác
        if (publish && success)
            Published?.Invoke(this);
    }

    private void OnPublished(SiteContentState sender)
    {
        if (ReferenceEquals(sender, this)) return;

        try
        {
            _root = _cache;
            Changed?.Invoke();
        }
        catch (Exception ex)
        {
            // Một phiên lỗi không được làm hỏng các phiên còn lại
            Console.Error.WriteLine($"Không cập nhật được một phiên: {ex.Message}");
        }
    }

    public void Dispose() => Published -= OnPublished;

    public string Text(string key, string fallback = "")
        => _root is { } r && r.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? fallback : fallback;

    public double Number(string key, double fallback)
        => _root is { } r && r.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) ? d : fallback;

    /// <summary>baseKey + "Vi" / "En", e.g. Localized("bannerDesc","en") reads bannerDescEn.</summary>
    public string Localized(string baseKey, string lang)
    {
        var t = Text(baseKey + (lang == "en" ? "En" : "Vi"));
        return string.IsNullOrEmpty(t) ? Text(baseKey + "Vi") : t;
    }

    public string CategoryName(string id, string lang)
    {
        if (_root is { } r && r.TryGetProperty("productCategories", out var cats) && cats.ValueKind == JsonValueKind.Array)
            foreach (var c in cats.EnumerateArray())
                if (c.TryGetProperty("id", out var cid) && cid.GetString() == id &&
                    c.TryGetProperty(lang == "en" ? "nameEn" : "nameVi", out var n) && n.GetString() is { Length: > 0 } name)
                    return name;
        return id?.Trim().ToLowerInvariant() switch
        {
            "frozen" => lang == "en" ? "IQF Frozen Produce" : "Nông sản cấp đông (IQF)",
            "freeze_dried" => lang == "en" ? "Freeze-Dried Products" : "Sản phẩm sấy thăng hoa",
            "cold_chain" => lang == "en" ? "Industrial Cold Storage" : "Kho lạnh công nghiệp",
            "retail_fruit" => lang == "en" ? "Retail Fruit" : "Trái cây bán lẻ",
            "retail_combo" => lang == "en" ? "Retail Combos" : "Combo bán lẻ",
            "crispy_dried" => lang == "en" ? "Crispy Dried Products" : "Sản phẩm sấy giòn",
            "retail_yogurt" => lang == "en" ? "Retail Yogurt" : "Sữa chua bán lẻ",
            "say_deo" => lang == "en" ? "Chewy Dried Products" : "Sản phẩm sấy dẻo",
            "say_gion" => lang == "en" ? "Crispy Dried Fruit" : "Trái cây sấy giòn",
            "soft_dried" => lang == "en" ? "Soft Dried Products" : "Sản phẩm sấy mềm",
            _ => (id ?? string.Empty).Replace('_', ' ')
        };
    }
}