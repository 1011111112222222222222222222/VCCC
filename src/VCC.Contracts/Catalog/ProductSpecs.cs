using System.Text.Json;

namespace VCC.Contracts.Catalog;

/// <summary>Helpers to read the free-form "specs" JSON of a product.</summary>
public static class ProductSpecs
{
    public static List<ProductOptionDto> ParseOptions(string? specs)
    {
        var result = new List<ProductOptionDto>();

        if (!TryRoot(specs, out var root, out var doc))
            return result;

        using (doc)
        {
            if (!root.TryGetProperty("options", out var opts) ||
                opts.ValueKind != JsonValueKind.Array)
                return result;

            foreach (var o in opts.EnumerateArray())
            {
                if (o.ValueKind != JsonValueKind.Object)
                    continue;

                var label = o.TryGetProperty("label", out var l) &&
                            l.ValueKind == JsonValueKind.String
                    ? l.GetString() ?? ""
                    : "";

                var price = o.TryGetProperty("price", out var pr) &&
                            pr.ValueKind == JsonValueKind.Number &&
                            pr.TryGetDouble(out var d1)
                    ? d1 : 0;

                var originalPrice = o.TryGetProperty("originalPrice", out var op) &&
                                    op.ValueKind == JsonValueKind.Number &&
                                    op.TryGetDouble(out var d2)
                    ? d2 : 0;

                var weight = o.TryGetProperty("weight", out var w) &&
                             w.ValueKind == JsonValueKind.String
                    ? w.GetString()
                    : null;

                result.Add(new ProductOptionDto
                {
                    Label = label,
                    Price = price,
                    Weight = weight,
                    OriginalPrice = originalPrice
                });
            }
        }

        return result;
    }
    /// <summary>Reads either a plain string or a {"vi": "...", "en": "..."} object.</summary>
    public static string? Localized(string? specs, string key, string lang)
    {
        if (!TryRoot(specs, out var root, out var doc)) return null;
        using (doc)
        {
            if (!root.TryGetProperty(key, out var v)) return null;
            if (v.ValueKind == JsonValueKind.String) return v.GetString();
            if (v.ValueKind == JsonValueKind.Object)
            {
                if (v.TryGetProperty(lang, out var l) && l.ValueKind == JsonValueKind.String) return l.GetString();
                if (v.TryGetProperty("vi", out var vi) && vi.ValueKind == JsonValueKind.String) return vi.GetString();
            }
            return null;
        }
    }

    public static List<string> StringArray(string? specs, string key)
    {
        var list = new List<string>();
        if (!TryRoot(specs, out var root, out var doc)) return list;
        using (doc)
            if (root.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array)
                foreach (var e in v.EnumerateArray())
                    if (e.ValueKind == JsonValueKind.String && e.GetString() is { } s) list.Add(s);
        return list;
    }

    private static bool TryRoot(string? json, out JsonElement root, out JsonDocument doc)
    {
        root = default; doc = null!;
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            doc = JsonDocument.Parse(json);
            root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object) return true;
            doc.Dispose(); return false;
        }
        catch (JsonException) { return false; }
    }
}
