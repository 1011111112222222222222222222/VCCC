using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace VCC.Web.Services;

public record ApiResult<T>(bool Ok, T? Data, string? Error);

/// <summary>Base for every module client: adds the JWT of the current circuit and normalises errors.</summary>
public abstract class ApiClientBase(HttpClient http, AuthSession session)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    protected Task<ApiResult<T>> GetAsync<T>(string url) => SendAsync<T>(HttpMethod.Get, url);
    protected Task<ApiResult<T>> PostAsync<T>(string url, object? body) => SendAsync<T>(HttpMethod.Post, url, body);
    protected Task<ApiResult<T>> PutAsync<T>(string url, object? body) => SendAsync<T>(HttpMethod.Put, url, body);

    protected async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string url, object? body = null)
    {
        try
        {
            using var req = new HttpRequestMessage(method, url);
            if (session.Token is { } token) req.Headers.Authorization = new("Bearer", token);
            if (body is not null) req.Content = JsonContent.Create(body, body.GetType(), null, Json);
            using var res = await http.SendAsync(req);
            if (res.IsSuccessStatusCode)
            {
                if (res.StatusCode == HttpStatusCode.NoContent || res.Content.Headers.ContentLength == 0) return new(true, default, null);
                return new(true, await res.Content.ReadFromJsonAsync<T>(Json), null);
            }
            return new(false, default, await ReadError(res));
        }
        catch (Exception ex) { return new(false, default, "Không kết nối được API: " + ex.Message); }
    }

    private static async Task<string> ReadError(HttpResponseMessage res)
    {
        try
        {
            var doc = await res.Content.ReadFromJsonAsync<JsonElement>(Json);
            if (doc.TryGetProperty("message", out var m)) return m.GetString() ?? "Có lỗi xảy ra.";
            if (doc.TryGetProperty("errors", out var e) && e.ValueKind == JsonValueKind.Object)
                foreach (var p in e.EnumerateObject()) foreach (var msg in p.Value.EnumerateArray()) return msg.GetString() ?? "Dữ liệu không hợp lệ.";
            if (doc.TryGetProperty("title", out var t)) return t.GetString() ?? "Có lỗi xảy ra.";
        }
        catch { }
        return res.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Phiên đăng nhập đã hết hạn.",
            HttpStatusCode.Forbidden => "Bạn không có quyền thực hiện thao tác này.",
            _ => $"Lỗi {(int)res.StatusCode}."
        };
    }

    protected static string Qs(params (string Key, object? Value)[] pairs)
    {
        var parts = pairs.Where(p => p.Value is not null && !string.IsNullOrWhiteSpace(p.Value.ToString()))
            .Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value is bool b ? b.ToString().ToLowerInvariant() : p.Value!.ToString()!)}");
        var s = string.Join("&", parts);
        return s.Length == 0 ? "" : "?" + s;
    }
}
