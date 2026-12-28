using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.Text;
using System.Text.Json;
using VCC.Domain.Analytics;
using VCC.Infrastructure.Persistence;

namespace VCC.Api.Controllers;

[ApiController]
[Route("api/analytics")]
public class AnalyticsController(
    VccDbContext db,
    IConfiguration config,
    IHttpClientFactory httpClientFactory,
    IMemoryCache cache) : ControllerBase
{
    [HttpPost("track")]
    public async Task<IActionResult> Track([FromBody] TrackReq req)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(req.VisitorId) || string.IsNullOrWhiteSpace(req.Path) || req.Path.StartsWith("/admin", StringComparison.OrdinalIgnoreCase))
            {
                return Ok(new { ok = true, ignored = true });
            }

            var cleanPath = req.Path.Split('?')[0].TrimEnd('/');
            if (string.IsNullOrEmpty(cleanPath)) cleanPath = "/";

            // Chặn cộng double trong 15 giây cho cùng 1 trình duyệt trên cùng 1 trang
            var dedupKey = $"vcc_track_{req.VisitorId}_{cleanPath}";
            if (cache.TryGetValue(dedupKey, out _))
            {
                return Ok(new { ok = true, deduplicated = true });
            }
            cache.Set(dedupKey, true, TimeSpan.FromMilliseconds(1500));

            var vnNow = DateTime.UtcNow.AddHours(7);
            var today = vnNow.Date;

            db.PageViews.Add(new PageView
            {
                Id = Guid.NewGuid().ToString("N"),
                VisitorId = req.VisitorId,
                Path = cleanPath,
                VisitedDate = today,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();

            // Xóa cache thống kê ngay lập tức để trang /admin/analytics cập nhật +1 tức thì
            cache.Remove("vcc_analytics_daily_7");
            cache.Remove("vcc_analytics_daily_14");
            cache.Remove("vcc_analytics_daily_30");
            cache.Remove("vcc_analytics_daily_90");

            return Ok(new { ok = true, counted = 1 });
        }
        catch (Exception ex)
        {
            var realError = ex.InnerException?.Message ?? ex.Message;
            Console.WriteLine($"[API TRACK SQL ERROR] {realError}");
            return Ok(new { ok = false, message = realError });
        }
    }


    [HttpGet("daily")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Daily([FromQuery] int days = 14)
    {
        try
        {
            if (days <= 0 || days > 90) days = 14;
            var cacheKey = $"vcc_analytics_daily_{days}";

            if (cache.TryGetValue(cacheKey, out List<DailyStatDto>? cachedData) && cachedData != null)
                return Ok(cachedData);

            var fromDate = DateTime.UtcNow.AddHours(7).Date.AddDays(-days + 1);
            var data = await db.PageViews
                .AsNoTracking()
                .Where(x => x.VisitedDate >= fromDate)
                .GroupBy(x => x.VisitedDate)
                .Select(g => new DailyStatDto
                {
                    Date = g.Key,
                    TotalViews = g.Count(),
                    UniqueVisitors = g.Select(x => x.VisitorId).Distinct().Count()
                })
                .OrderByDescending(x => x.Date)
                .ToListAsync();

            cache.Set(cacheKey, data, TimeSpan.FromMinutes(1));
            return Ok(data);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[API DAILY ERROR] {ex.Message}");
            return Ok(new List<DailyStatDto>());
        }
    }

    [HttpGet("chat/sessions")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ChatSessions()
    {
        const string cacheKey = "vcc_admin_chat_sessions_all";
        if (cache.TryGetValue(cacheKey, out object? cached) && cached is not null)
            return Ok(cached);

        try
        {
            // Truy vấn phẳng 1 lượt duy nhất, không dùng sub-query lồng nhau gây chậm PostgreSQL
            var allMsgs = await db.ChatMessages
                .AsNoTracking()
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => new
                {
                    x.SessionId,
                    x.CustomerName,
                    x.CustomerPhone,
                    x.Sender,
                    x.Message,
                    x.IsRead,
                    x.CreatedAt
                })
                .ToListAsync();

            var sessions = allMsgs
                .GroupBy(x => x.SessionId)
                .Select(g =>
                {
                    var latest = g.First();
                    return new
                    {
                        SessionId = g.Key,
                        CustomerName = g.Select(x => x.CustomerName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "",
                        CustomerPhone = g.Select(x => x.CustomerPhone).FirstOrDefault(p => !string.IsNullOrWhiteSpace(p)) ?? "",
                        LastMessage = latest.Message ?? "",
                        LastTime = latest.CreatedAt,
                        UnreadCount = g.Count(x => !x.IsRead && x.Sender == "Customer")
                    };
                })
                .OrderByDescending(x => x.LastTime)
                .ToList();

            cache.Set(cacheKey, sessions, TimeSpan.FromSeconds(15));
            return Ok(sessions);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[CHAT SESSIONS ERROR] {ex.Message}");
            return Ok(Array.Empty<object>());
        }
    }

    [HttpGet("chat/{sessionId}")]
    public async Task<IActionResult> Messages(string sessionId)
    {
        try
        {
            // Lấy 200 tin MỚI NHẤT rồi xếp lại theo thời gian
            var msgs = await db.ChatMessages
                .AsNoTracking()
                .Where(x => x.SessionId == sessionId)
                .OrderByDescending(x => x.CreatedAt)
                .Take(200)
                .Select(x => new ChatMsgDto
                {
                    Sender = x.Sender,
                    Message = x.Message,
                    CreatedAt = x.CreatedAt
                })
                .ToListAsync();
            msgs.Reverse();

            // Chỉ đánh dấu đã đọc khi nhân viên mở hội thoại
            if (IsStaff())
            {
                await db.ChatMessages
                    .Where(x => x.SessionId == sessionId && x.Sender == "Customer" && !x.IsRead)
                    .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsRead, true));
            }

            return Ok(msgs);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[API CHAT MESSAGES ERROR] {ex.Message}");
            return Ok(new List<ChatMsgDto>());
        }
    }

    private bool IsStaff() =>
        User.IsInRole("ADMIN") || User.IsInRole("MANAGER") || User.IsInRole("SALE");

    private static string RemoveDiacritics(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var norm = text.ToLowerInvariant().Trim().Normalize(System.Text.NormalizationForm.FormD);
        var sb = new System.Text.StringBuilder(norm.Length);
        foreach (var c in norm)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        return System.Text.RegularExpressions.Regex.Replace(
            sb.ToString().Normalize(System.Text.NormalizationForm.FormC).Replace('đ', 'd'),
            @"[^a-z0-9\s]", " ").Trim();
    }

    private async Task<string> GetFastLocalFallbackAsync(string? q, CancellationToken ct = default)
    {
        var lower = (q ?? "").ToLowerInvariant();
        if (lower.Contains("cấp đông") || lower.Contains("cap dong") || lower.Contains("iqf") || lower.Contains("đông lạnh"))
            return "Dạ công nghệ Cấp Đông Nhanh Rời Từng Phần (IQF) tại Vietcold Chain sử dụng dải nhiệt độ âm sâu (-35°C đến -45°C) giúp giữ trọn 98% cấu trúc tế bào, màu sắc và hương vị tươi ngon của nông sản/trái cây. Anh/chị để lại SĐT/Zalo hoặc gọi 0963.543.039 để nhận báo giá sỉ mặt hàng IQF nhé!";
        if (lower.Contains("sấy thăng hoa") || lower.Contains("say thang hoa"))
            return "Dạ công nghệ Sấy Thăng Hoa (Freeze Drying) của VCC giúp nông sản giòn xốp, giữ nguyên hình dáng và bảo toàn tới 97% dưỡng chất. Anh/chị đang quan tâm dòng trái cây hay sữa chua sấy thăng hoa ạ?";
        if (lower.Contains("sấy giòn") || lower.Contains("sấy dẻo"))
            return "Dạ VCC cung cấp đầy đủ nông sản Sấy Giòn chân không và Sấy Dẻo tự nhiên đạt chuẩn xuất khẩu FDA, ISO 22000, HACCP và HALAL. Anh/chị để lại SĐT/Zalo để nhận bảng giá chi tiết nhé!";

        var stopWords = new HashSet<string> { "toi", "muon", "mua", "hoi", "gia", "tu", "van", "san", "pham", "co", "khong", "ban", "bao", "nhieu", "cho", "xin", "loai", "hang", "em", "anh", "chi", "shop", "ad", "oi", "nha", "nhe" };
        var keywords = RemoveDiacritics(q)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => !stopWords.Contains(w) && w.Length >= 2)
            .Distinct()
            .ToList();

        if (keywords.Any())
        {
            try
            {
                var rawList = ((System.Collections.IEnumerable)db.Products).Cast<object>().ToList();
                var matched = rawList
                    .Where(p => {
                        var activeProp = p.GetType().GetProperty("IsActive") ?? p.GetType().GetProperty("IsPublished");
                        return activeProp == null || activeProp.GetValue(p) is not bool b || b;
                    })
                    .Select(p => {
                        var t = p.GetType();
                        var name = t.GetProperty("Name")?.GetValue(p)?.ToString() ?? "";
                        var desc = (t.GetProperty("ShortDescription") ?? t.GetProperty("Description"))?.GetValue(p)?.ToString() ?? "";
                        var priceObj = t.GetProperty("Price")?.GetValue(p);
                        decimal price = priceObj != null ? Convert.ToDecimal(priceObj) : 0;

                        var normName = RemoveDiacritics(name);
                        var normDesc = RemoveDiacritics(desc);

                        int score = keywords.Count(kw => normName.Contains(kw)) * 5 +
                                    keywords.Count(kw => normDesc.Contains(kw)) * 1;
                        return new { Name = name, Price = price, Score = score };
                    })
                    .Where(x => x.Score > 0)
                    .OrderByDescending(x => x.Score)
                    .Take(4)
                    .ToList();

                if (matched.Any())
                {
                    var lines = matched.Select(m => m.Price > 0
                        ? $"• {m.Name} – Giá: {m.Price:N0}đ"
                        : $"• {m.Name} (Liên hệ báo giá sỉ/lẻ)");
                    return $"Dạ bên em đang kinh doanh các sản phẩm liên quan đến \"{q?.Trim()}\" gồm:\n{string.Join("\n", lines)}\nAnh/chị quan tâm dòng nào hoặc cần lấy số lượng sỉ/OEM, để lại SĐT/Zalo phía trên để em gửi bảng giá chi tiết nhé!";
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[BOT PRODUCT SEARCH ERROR] {ex.Message}");
            }
        }

        if (lower.Contains("s\u1ea7u") || System.Text.RegularExpressions.Regex.IsMatch(RemoveDiacritics(q), @"\b(ri\s*6|mon\s*thong|sau\s*rieng)\b"))
        {
            return "Dạ Vietcold Chain hiện có sẵn Sầu Riêng Sấy Thăng Hoa (giòn xốp, giữ trọn vị béo thơm tự nhiên) và Sầu Riêng Cấp Đông IQF (múi/cơm sầu riêng xuất khẩu). Anh/chị cần báo giá bán lẻ hay nhập sỉ/OEM số lượng lớn để em gửi bảng giá chi tiết ạ?";
        }
        return "Dạ em đã ghi nhận câu hỏi của anh/chị! Để được tư vấn chi tiết về sản phẩm Sấy Thăng Hoa, Cấp Đông IQF hoặc nhận bảng giá nhanh nhất, anh/chị vui lòng để lại SĐT/Zalo ở ô phía trên hoặc gọi Hotline/Zalo 0963.543.039 ạ.";
    }

    private async Task<string> GenerateGeminiReplyAsync(string sessionId, string userMessage, CancellationToken ct)
    {
        var fallbackMsg = (await GetFastLocalFallbackAsync(userMessage));
        var apiKey = config["Gemini:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
            return fallbackMsg;

        try
        {
            // Cache danh sách sản phẩm trong RAM 30 phút
            var catalogText = await cache.GetOrCreateAsync("vcc_bot_products_prompt", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30);
                var products = await db.Products
                    .AsNoTracking()
                    .Where(p => p.IsActive)
                    .OrderBy(p => p.SortOrder)
                    .Select(p => new
                    {
                        p.TitleVi,
                        p.Category,
                        p.RetailWeight,
                        p.RetailPrice,
                        p.IsRetail,
                        p.Moq,
                        p.Temperature,
                        p.ShortDescVi
                    })
                    .ToListAsync(ct);

                var sb = new StringBuilder();
                foreach (var p in products)
                {
                    var priceInfo = p.IsRetail && p.RetailPrice.HasValue
                        ? $"Giá lẻ: {p.RetailPrice.Value:N0} VNĐ ({p.RetailWeight ?? "gói"})"
                        : "Hàng sỉ / OEM xuất khẩu (Liên hệ báo giá)";
                    var moqInfo = !string.IsNullOrWhiteSpace(p.Moq) ? $" | MOQ sỉ: {p.Moq}" : "";
                    var tempInfo = !string.IsNullOrWhiteSpace(p.Temperature) ? $" | Bảo quản: {p.Temperature}" : "";
                    sb.AppendLine($"- {p.TitleVi} [Danh mục: {p.Category}]: {priceInfo}{moqInfo}{tempInfo}. Mô tả: {p.ShortDescVi}");
                }
                return sb.ToString();
            });

            // Lấy 7 tin mới nhất, bỏ tin vừa lưu để không lặp câu hỏi trong prompt
            var recent = await db.ChatMessages
                .AsNoTracking()
                .Where(m => m.SessionId == sessionId)
                .OrderByDescending(m => m.CreatedAt)
                .Take(7)
                .ToListAsync(ct);

            var sbHistory = new StringBuilder();
            foreach (var h in recent.Skip(1).Reverse())
            {
                var role = h.Sender == "Customer" ? "Khách hàng" : "Linh (VCC)";
                sbHistory.AppendLine($"{role}: {h.Message}");
            }

            var systemPrompt = $"""
                Bạn là Linh, nhân viên tư vấn bán hàng của Vietcold Chain (VCC), chuyên cung cấp nông sản sấy thăng hoa, sấy giòn, sấy dẻo, trái cây cấp đông IQF và gia công OEM xuất khẩu.
                Quy tắc trả lời:
                1. Xưng "em", gọi khách là "anh/chị". Thân thiện, chuyên nghiệp, ngắn gọn (tối đa 3-4 câu).
                2. Chỉ dựa trên DANH SÁCH SẢN PHẨM dưới đây, không tự bịa giá.
                3. Nếu khách hỏi giá sỉ/OEM hoặc sản phẩm chưa niêm yết giá, mời khách để lại SĐT/Zalo ở ô phía trên hoặc gọi Hotline 0963.543.039.
                4. Trả lời bằng tiếng Việt (nếu khách nhắn tiếng Anh thì trả lời bằng tiếng Anh).
                5. "Ri6" and "Monthong" are durian varieties. A short message with these names is a question about durian.
                DANH SÁCH SẢN PHẨM HIỆN CÓ CỦA VCC:
                {catalogText}
                LỊCH SỬ TRÒ CHUYỆN GẦN ĐÂY:
                {sbHistory}
                """;

            var payload = new
            {
                systemInstruction = new { parts = new[] { new { text = systemPrompt } } },
                contents = new[] { new { role = "user", parts = new[] { new { text = userMessage } } } },
                generationConfig = new
                {
                    maxOutputTokens = 1024,
                    thinkingConfig = new { thinkingLevel = "minimal" }
                }
            };

            var model = config["Gemini:Model"] ?? "gemini-3.5-flash-lite";
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(8));

            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Add("x-goog-api-key", apiKey.Trim());
            request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            var client = httpClientFactory.CreateClient();
            using var response = await client.SendAsync(request, timeoutCts.Token);
            var json = await response.Content.ReadAsStringAsync(timeoutCts.Token);

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"[GEMINI ERROR] Status: {response.StatusCode} | Body: {json}");
                return fallbackMsg;
            }

            using var doc = JsonDocument.Parse(json);
            var parts = doc.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts");

            var reply = string.Concat(parts.EnumerateArray()
                .Where(p => !(p.TryGetProperty("thought", out var t) && t.ValueKind == JsonValueKind.True))
                .Select(p => p.TryGetProperty("text", out var text) ? text.GetString() : ""));

            return string.IsNullOrWhiteSpace(reply) ? fallbackMsg : reply.Trim();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[GEMINI EXCEPTION] {ex.Message}");
            return fallbackMsg;
        }
    }
}

public record TrackReq(string VisitorId, string Path);
public record ChatSendReq(string SessionId, string Sender, string Message, string? CustomerName, string? CustomerPhone);
public class ChatSendRes { public bool Ok { get; set; } public string? BotReply { get; set; } }
public class DailyStatDto { public DateTime Date { get; set; } public int TotalViews { get; set; } public int UniqueVisitors { get; set; } }
public class ChatSessionDto { public string SessionId { get; set; } = ""; public string CustomerName { get; set; } = ""; public string CustomerPhone { get; set; } = ""; public string LastMessage { get; set; } = ""; public DateTime LastTime { get; set; } public int UnreadCount { get; set; } }
public class ChatMsgDto { public string Sender { get; set; } = ""; public string Message { get; set; } = ""; public DateTime CreatedAt { get; set; } }



