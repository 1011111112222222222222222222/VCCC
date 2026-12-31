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

        [HttpGet("recent")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Recent([FromQuery] int take = 50)
    {
        try
        {
            if (take <= 0 || take > 200) take = 50;
            var cacheKey = $"vcc_analytics_recent_{take}";
            if (cache.TryGetValue(cacheKey, out List<RecentVisitDto>? cached) && cached != null)
                return Ok(cached);

            var rows = await db.PageViews
                .AsNoTracking()
                .OrderByDescending(x => x.CreatedAt)
                .Take(take)
                .Select(x => new RecentVisitDto
                {
                    Id = x.Id,
                    VisitorId = x.VisitorId,
                    Path = x.Path,
                    IpAddress = x.IpAddress ?? "",
                    UserAgent = x.UserAgent ?? "",
                    VisitedAtVn = x.CreatedAt.AddHours(7)
                })
                .ToListAsync();

            cache.Set(cacheKey, rows, TimeSpan.FromSeconds(10));
            return Ok(rows);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[API RECENT VISITS ERROR] {ex.Message}");
            return Ok(new List<RecentVisitDto>());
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

    [HttpPost("chat/send")]
    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public async Task<IActionResult> SendChat([FromBody] ChatSendReq req, CancellationToken ct)
    {
        var text = (req.Message ?? "").Trim();
        if (text.Length == 0 || string.IsNullOrWhiteSpace(req.SessionId)) return BadRequest();
        if (text.Length > 1000) text = text.Substring(0, 1000);

        async Task SaveAsync(string sender, string message)
        {
            try
            {
                db.ChatMessages.Add(new VCC.Domain.Analytics.ChatMessage
                {
                    SessionId = req.SessionId, Sender = sender, Message = message,
                    CustomerName = req.CustomerName, CustomerPhone = req.CustomerPhone
                });
                await db.SaveChangesAsync(ct);
            }
            catch (Exception ex) { Console.WriteLine($"[CHAT SAVE ERROR] {ex.Message}"); }
        }

        await SaveAsync("Customer", text);
        var reply = text.StartsWith("Khách để lại SĐT")
            ? "Dạ em đã nhận số của anh/chị, bên em sẽ liên hệ sớm ạ."
            : await GenerateGeminiReplyAsync(req.SessionId, text, ct);
        await SaveAsync("Bot", reply);

        return Ok(new ChatSendRes { Ok = true, BotReply = reply });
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
        try
        {
            var rows = await db.Products.AsNoTracking()
                .Where(p => p.IsActive)
                .OrderBy(p => p.SortOrder)
                .Select(p => new { p.TitleVi, p.Category, p.ShortDescVi, p.RetailWeight, p.IsRetail, p.RetailPrice })
                .ToListAsync(ct);

            var items = rows.Select(p => new LocalBot.Item(
                p.TitleVi ?? "", Convert.ToString(p.Category) ?? "", p.ShortDescVi ?? "",
                p.RetailWeight, p.IsRetail ? (decimal?)p.RetailPrice : null)).ToList();

            return LocalBot.Reply(q, items);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[BOT PRODUCT SEARCH ERROR] {ex.Message}");
            return "Dạ hệ thống đang bận một chút, anh/chị nhắn lại giúp em hoặc gọi 0963.543.039 ạ.";
        }
    }

    private async Task<string> GenerateGeminiReplyAsync(string sessionId, string userMessage, CancellationToken ct)
    {
        // Lazy fallback chỉ chạy khi Gemini lỗi/timeout
        var apiKey = config["Gemini:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
            return await GetFastLocalFallbackAsync(userMessage, ct);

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
                Bạn là Linh, tư vấn viên của Vietcold Chain (VCC): nông sản sấy thăng hoa, sấy giòn, sấy dẻo, trái cây cấp đông IQF và gia công OEM.
                
                CÁCH NÓI CHUYỆN
                - Xưng "em", gọi "anh/chị". Nói như người bán hàng đang nhắn tin: ấm áp, ngắn, thường 1-3 câu.
                - Trả lời thẳng vào câu khách vừa hỏi trước, rồi mới gợi ý thêm nếu thật sự hữu ích.
                - Không mở đầu bằng "Dạ em đã ghi nhận". Không chào lại nếu đã chào. Không lặp câu đã nói trong lịch sử.
                - Khách hỏi chung chung thì hỏi lại đúng 1 câu để hiểu nhu cầu (ăn vặt, làm quà, làm nguyên liệu, mua sỉ).
                - Khách hỏi tư vấn chọn món thì gợi ý 1-2 món trong danh sách và nói ngắn lý do.
                - Chỉ viết chữ thường, không dùng Markdown, không dùng dấu **.
                - Khách viết tiếng Anh thì trả lời tiếng Anh.
                
                SẢN PHẨM VÀ GIÁ
                - Chỉ nhắc sản phẩm, giá, quy cách, MOQ có trong DANH SÁCH. Ghi đúng tên, đúng số, đúng quy cách.
                - Không tự đặt ra giá, khuyến mãi, tồn kho, phí ship, thời gian giao hay công dụng sức khỏe.
                - Món không có giá thì nói cần báo giá. Món không có trong danh sách thì nói chưa thấy và gợi ý món gần nhất.
                - "Ri6" và "Monthong" là giống sầu riêng.
                
                LIÊN HỆ
                - Chỉ xin SĐT/Zalo (hoặc đưa hotline 0963.543.039) khi khách muốn đặt hàng, hỏi giá sỉ/OEM, hoặc có câu hỏi em không trả lời được. Đã mời rồi thì không mời lại.
                
                DANH SÁCH SẢN PHẨM:
                {catalogText}
                LỊCH SỬ TRÒ CHUYỆN:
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

            var model = config["Gemini:Model"] ?? "gemini-2.5-flash";
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Add("x-goog-api-key", apiKey.Trim());
            request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            var client = httpClientFactory.CreateClient();
            using var response = await client.SendAsync(request, timeoutCts.Token);
            var json = await response.Content.ReadAsStringAsync(timeoutCts.Token);

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"[GEMINI ERROR] Status: {response.StatusCode} | Body: {json}");
                return await GetFastLocalFallbackAsync(userMessage, ct);
            }

            using var doc = JsonDocument.Parse(json);
            var parts = doc.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts");

            var reply = string.Concat(parts.EnumerateArray()
                .Where(p => !(p.TryGetProperty("thought", out var t) && t.ValueKind == JsonValueKind.True))
                .Select(p => p.TryGetProperty("text", out var text) ? text.GetString() : ""));

            return string.IsNullOrWhiteSpace(reply) ? await GetFastLocalFallbackAsync(userMessage, ct) : reply.Trim();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[GEMINI EXCEPTION] {ex.Message}");
            return await GetFastLocalFallbackAsync(userMessage, ct);
        }
    }
}

public record TrackReq(string VisitorId, string Path);
public record ChatSendReq(string SessionId, string Sender, string Message, string? CustomerName, string? CustomerPhone);
public class ChatSendRes { public bool Ok { get; set; } public string? BotReply { get; set; } }
public class DailyStatDto { public DateTime Date { get; set; } public int TotalViews { get; set; } public int UniqueVisitors { get; set; } }
public class ChatSessionDto { public string SessionId { get; set; } = ""; public string CustomerName { get; set; } = ""; public string CustomerPhone { get; set; } = ""; public string LastMessage { get; set; } = ""; public DateTime LastTime { get; set; } public int UnreadCount { get; set; } }
public class ChatMsgDto { public string Sender { get; set; } = ""; public string Message { get; set; } = ""; public DateTime CreatedAt { get; set; } }


public class RecentVisitDto { public string Id { get; set; } = ""; public string VisitorId { get; set; } = ""; public string Path { get; set; } = ""; public string IpAddress { get; set; } = ""; public string UserAgent { get; set; } = ""; public DateTime VisitedAtVn { get; set; } }
