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

    [HttpPost("chat/send")]
    public async Task<IActionResult> SendChat([FromBody] ChatSendReq req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.SessionId) || string.IsNullOrWhiteSpace(req.Message) || req.Message.Length > 2000)
            return BadRequest(new ChatSendRes { Ok = false });

        var isCustomer = req.Sender == "Customer";
        // Khách không được giả mạo tin nhắn của Bot hoặc nhân viên
        if (!isCustomer && !IsStaff())
            return Forbid();

        try
        {
            db.ChatMessages.Add(new ChatMessage
            {
                SessionId = req.SessionId,
                CustomerName = req.CustomerName,
                CustomerPhone = req.CustomerPhone,
                Sender = req.Sender,
                Message = req.Message,
                IsRead = !isCustomer,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);

            string? botReply = null;

            if (isCustomer && !req.Message.StartsWith("Khách để lại SĐT/Zalo:"))
            {
                botReply = await GenerateGeminiReplyAsync(req.SessionId, req.Message, ct);

                db.ChatMessages.Add(new ChatMessage
                {
                    SessionId = req.SessionId,
                    Sender = "Bot",
                    Message = botReply,
                    IsRead = true,
                    CreatedAt = DateTime.UtcNow
                });
                await db.SaveChangesAsync(ct);
            }

            return Ok(new ChatSendRes { Ok = true, BotReply = botReply });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[API CHAT SEND ERROR] {ex.InnerException?.Message ?? ex.Message}");
            return Ok(new ChatSendRes
            {
                Ok = isCustomer,
                BotReply = isCustomer ? GetFastLocalFallback(req.Message) : null
            });
        }
    }

    [HttpGet("chat/sessions")][ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [Authorize(Roles = "ADMIN,MANAGER,SALE")]
    public async Task<IActionResult> Sessions()
    {
        try
        {
            var cutoff = DateTime.UtcNow.AddDays(-30);
            var list = await db.ChatMessages
                .AsNoTracking()
                .Where(x => x.CreatedAt >= cutoff)
                .GroupBy(x => x.SessionId)
                .Select(g => new ChatSessionDto
                {
                    SessionId = g.Key,
                    CustomerName = g.Where(x => !string.IsNullOrEmpty(x.CustomerName)).Select(x => x.CustomerName!).FirstOrDefault() ?? "Khách vãng lai",
                    CustomerPhone = g.Where(x => !string.IsNullOrEmpty(x.CustomerPhone)).Select(x => x.CustomerPhone!).FirstOrDefault() ?? "",
                    LastMessage = g.OrderByDescending(x => x.CreatedAt).Select(x => x.Message).FirstOrDefault() ?? "",
                    LastTime = g.Max(x => x.CreatedAt),
                    UnreadCount = g.Count(x => x.Sender == "Customer" && !x.IsRead)
                })
                .OrderByDescending(x => x.LastTime)
                .Take(100)
                .ToListAsync();

            return Ok(list);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[API CHAT SESSIONS ERROR] {ex.Message}");
            return Ok(new List<ChatSessionDto>());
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

    private static string GetFastLocalFallback(string? q)
    {
        var lower = (q ?? "").ToLowerInvariant();
        if (lower.Contains("cấp đông") || lower.Contains("cap dong") || lower.Contains("iqf") || lower.Contains("đông lạnh"))
            return "Dạ công nghệ Cấp Đông Nhanh Rời Từng Phần (IQF) tại Vietcold Chain sử dụng dải nhiệt độ âm sâu (-35°C đến -45°C) giúp giữ trọn 98% cấu trúc tế bào, màu sắc và hương vị tươi ngon của nông sản/trái cây. Anh/chị để lại SĐT/Zalo hoặc gọi 0963.543.039 để nhận báo giá sỉ mặt hàng IQF nhé!";
        if (lower.Contains("sấy thăng hoa") || lower.Contains("say thang hoa"))
            return "Dạ công nghệ Sấy Thăng Hoa (Freeze Drying) của VCC giúp nông sản giòn xốp, giữ nguyên hình dáng và bảo toàn tới 97% dưỡng chất. Anh/chị đang quan tâm dòng trái cây hay sữa chua sấy thăng hoa ạ?";
        if (lower.Contains("sấy giòn") || lower.Contains("sấy dẻo"))
            return "Dạ VCC cung cấp đầy đủ nông sản Sấy Giòn chân không và Sấy Dẻo tự nhiên đạt chuẩn xuất khẩu FDA, ISO 22000, HACCP và HALAL. Anh/chị để lại SĐT/Zalo để nhận bảng giá chi tiết nhé!";
        return "Dạ em đã ghi nhận câu hỏi của anh/chị! Để được tư vấn chi tiết về sản phẩm Sấy Thăng Hoa, Cấp Đông IQF hoặc nhận bảng giá nhanh nhất, anh/chị vui lòng để lại SĐT/Zalo ở ô phía trên hoặc gọi Hotline/Zalo 0963.543.039 ạ.";
    }

    private async Task<string> GenerateGeminiReplyAsync(string sessionId, string userMessage, CancellationToken ct)
    {
        var fallbackMsg = GetFastLocalFallback(userMessage);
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
