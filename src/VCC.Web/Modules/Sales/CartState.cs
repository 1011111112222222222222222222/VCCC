using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace VCC.Web.Modules.Sales;

public class CartLine
{
    public string ProductId { get; set; } = "";
    public string Slug { get; set; } = "";
    public string TitleVi { get; set; } = "";
    public string TitleEn { get; set; } = "";
    public string? OptionLabel { get; set; }
    public double Price { get; set; }
    public int Quantity { get; set; } = 1;
    public string? Image { get; set; }
}

/// <summary>Client-side shopping cart persisted in protected local storage.</summary>
public class CartState(ProtectedLocalStorage store)
{
    private const string Key = "vcc_cart";
    private bool _loaded;
    public List<CartLine> Lines { get; private set; } = new();
    public int Count => Lines.Sum(l => l.Quantity);
    public double Subtotal => Lines.Sum(l => l.Price * l.Quantity);
    public bool IsOpen { get; private set; }
    public event Action? Changed;

    public void Open()
    {
        IsOpen = true;
        Changed?.Invoke();
    }

    public void Close()
    {
        IsOpen = false;
        Changed?.Invoke();
    }

    public async Task InitAsync()
    {
        if (_loaded) return;
        try
        {
            var r = await store.GetAsync<List<CartLine>>(Key);
            if (r.Success && r.Value is { } v) Lines = v;
        }
        catch { }
        _loaded = true;
        Changed?.Invoke();
    }

    public async Task AddAsync(CartLine line)
    {
        static string NormOpt(string? s) => string.IsNullOrWhiteSpace(s) || s.Trim().Equals("Tiêu chuẩn", StringComparison.OrdinalIgnoreCase)
            ? ""
            : s.Trim().ToLowerInvariant();

        var targetOpt = NormOpt(line.OptionLabel);
        var targetTitle = (line.TitleVi ?? "").Trim();

        var ex = Lines.FirstOrDefault(l =>
            NormOpt(l.OptionLabel) == targetOpt &&
            (
                l.ProductId == line.ProductId ||
                (!string.IsNullOrEmpty(targetTitle) &&
                 string.Equals((l.TitleVi ?? "").Trim(), targetTitle, StringComparison.OrdinalIgnoreCase) &&
                 Math.Abs(l.Price - line.Price) < 1)
            )
        );

        if (ex is null)
        {
            line.OptionLabel = string.IsNullOrWhiteSpace(line.OptionLabel) ? "" : line.OptionLabel.Trim();
            Lines.Add(line);
        }
        else
        {
            ex.Quantity += line.Quantity;
        }
        await SaveAsync();
    }

    public async Task SetQuantityAsync(CartLine line, int qty)
    {
        line.Quantity = Math.Clamp(qty, 1, 999);
        await SaveAsync();
    }

    public async Task RemoveAsync(CartLine line) { Lines.Remove(line); await SaveAsync(); }
    public async Task ClearAsync() { Lines.Clear(); await SaveAsync(); }

    private async Task SaveAsync()
    {
        try { await store.SetAsync(Key, Lines); } catch { }
        Changed?.Invoke();
    }
}
