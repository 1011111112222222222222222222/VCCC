using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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
    IHttpClientFactory httpClientFactory) : ControllerBase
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
            var vnNow = DateTime.UtcNow.AddHours(7);
            var today = vnNow.Date;
            var limitTime = DateTime.UtcNow.AddSeconds(-5);

            var exists = await db.PageViews.AnyAsync(x =>
                x.VisitorId == req.VisitorId && x.Path == req.Path && x.CreatedAt >= limitTime);

            if (!exists)
            {
                db.PageViews.Add(new PageView
                {
                    Id = Guid.NewGuid().ToString("N"),
                    VisitorId = req.VisitorId,
                    Path = req.Path,
                    VisitedDate = today,
                    CreatedAt = DateTime.UtcNow
                });
                await db.SaveChangesAsync();
            }
            return Ok(new { ok = true });
        }
        catch (Exception ex)
        {
            var realError = ex.InnerException?.Message ?? ex.Message;
            Console.WriteLine($"[API TRACK SQL ERROR] {realError}");
            return StatusCode(500, new { message = realError });
        }
    }
    [HttpGet("daily")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Daily([FromQuery] int days = 14)
    {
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

        return Ok(data);
    }

    [HttpPost("chat/send")]
    public async Task<IActionResult> SendChat([FromBody] ChatSendReq req, CancellationToken ct)
    {
        // 1. Lưu tin nhắn của khách
        var msg = new ChatMessage
        {
            SessionId = req.SessionId,
            CustomerName = req.CustomerName,
            CustomerPhone = req.CustomerPhone,
            Sender = req.Sender,
            Message = req.Message,
            IsRead = req.Sender != "Customer",
            CreatedAt = DateTime.UtcNow
        };
        db.ChatMessages.Add(msg);
        await db.SaveChangesAsync(ct);

        string? botReply = null;

        // 2. Nếu là khách nhắn (và không phải tin nhắn hệ thống tự động lưu SĐT) -> Gọi AI trả lời
        if (req.Sender == "Customer" && !req.Message.StartsWith("Khách để lại SĐT/Zalo:"))
        {
            botReply = await GenerateGeminiReplyAsync(req.SessionId, req.Message, ct);

            if (!string.IsNullOrWhiteSpace(botReply))
            {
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
        }

        return Ok(new ChatSendRes { Ok = true, BotReply = botReply });
    }

    [HttpGet("chat/sessions")]

    [Authorize(Roles = "ADMIN,MANAGER,SALE")]
    public async Task<IActionResult> Sessions()
    {
        var list = await db.ChatMessages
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
            .ToListAsync();

        return Ok(list);
    }

    [HttpGet("chat/{sessionId}")]
    public async Task<IActionResult> Messages(string sessionId)
    {
        var msgs = await db.ChatMessages
            .Where(x => x.SessionId == sessionId)
            .OrderBy(x => x.CreatedAt)
            .Select(x => new ChatMsgDto
            {
                Sender = x.Sender,
                Message = x.Message,
                CreatedAt = x.CreatedAt
            })
            .ToListAsync();

        var unread = await db.ChatMessages.Where(x => x.SessionId == sessionId && x.Sender == "Customer" && !x.IsRead).ToListAsync();
        if (unread.Count > 0)
        {
            unread.ForEach(x => x.IsRead = true);
            await db.SaveChangesAsync();
        }

        return Ok(msgs);
    }

    private async Task<string> GenerateGeminiReplyAsync(string sessionId, string userMessage, CancellationToken ct)
    {
        const string fallbackMsg = "Dạ hiện tại hệ thống tư vấn tự động đang bận một chút, anh/chị vui lòng để lại SĐT hoặc Zalo ở ô màu vàng phía dưới để chuyên viên kinh doanh Vietcold Chain báo giá chi tiết ngay ạ!";
        var apiKey = config["Gemini:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
            return fallbackMsg;

                try
        {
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

            var sbCatalog = new StringBuilder();
            foreach (var p in products)
            {
                var priceInfo = p.IsRetail && p.RetailPrice.HasValue
                    ? $"Giá lẻ: {p.RetailPrice.Value:N0} VNĐ ({p.RetailWeight ?? "gói"})"
                    : "Hàng sỉ / OEM xuất khẩu (Liên hệ báo giá)";
                var moqInfo = !string.IsNullOrWhiteSpace(p.Moq) ? $" | MOQ sỉ: {p.Moq}" : "";
                var tempInfo = !string.IsNullOrWhiteSpace(p.Temperature) ? $" | Bảo quản: {p.Temperature}" : "";
                sbCatalog.AppendLine($"- {p.TitleVi} [Danh mục: {p.Category}]: {priceInfo}{moqInfo}{tempInfo}. Mô tả: {p.ShortDescVi}");
            }

            var recentHistory = await db.ChatMessages
                .AsNoTracking()
                .Where(m => m.SessionId == sessionId)
                .OrderByDescending(m => m.CreatedAt)
                .Take(6)
                .OrderBy(m => m.CreatedAt)
                .ToListAsync(ct);

            var sbHistory = new StringBuilder();
            foreach (var h in recentHistory)
            {
                var role = h.Sender == "Customer" ? "Khách hàng" : "Linh (VCC)";
                sbHistory.AppendLine($"{role}: {h.Message}");
            }

            var systemPrompt = $"""
                Bạn là Linh – Nhân viên tư vấn bán hàng của Vietcold Chain (VCC), chuyên cung cấp nông sản sấy thăng hoa, trái cây cấp đông IQF và gia công OEM xuất khẩu.
                Quy tắc trả lời:
                1. Xưng "em", gọi khách là "anh/chị". Giọng điệu thân thiện, chuyên nghiệp, ngắn gọn (tối đa 3-5 câu, dễ đọc trên khung chat nhỏ).
                2. Chỉ tư vấn và báo giá dựa trên DANH SÁCH SẢN PHẨM dưới đây. Không tự bịa ra sản phẩm hoặc giá không có trong danh sách.
                3. Nếu khách hỏi sản phẩm không có hoặc hỏi giá sỉ/OEM số lượng lớn, hãy báo hiện chưa có sẵn trên web/cần tính theo số lượng và mời khách để lại SĐT/Zalo ở ô màu vàng bên dưới để nhân viên kinh doanh gửi bảng giá sỉ tốt nhất.
                4. Trả lời bằng tiếng Việt (nếu khách nhắn tiếng Anh thì trả lời bằng tiếng Anh).

                DANH SÁCH SẢN PHẨM HIỆN CÓ CỦA VCC:
                {sbCatalog}

                LỊCH SỬ TRÒ CHUYỆN GẦN ĐÂY:
                {sbHistory}
                """;

            var payload = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new { text = $"{systemPrompt}\nKhách hàng vừa hỏi: {userMessage}\nLinh (VCC) trả lời:" }
                        }
                    }
                },
                generationConfig = new
                {
                    temperature = 0.4,
                    maxOutputTokens = 350
                }
            };

            var client = httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(15);

            var host = "generativelanguage" + ".googleapis" + ".com";
            var url = $"https://{host}/v1beta/models/gemini-3.5-flash-lite:generateContent?key={apiKey.Trim()}";
            using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var response = await client.PostAsync(url, content, ct);

            var json = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"[GEMINI ERROR] Status: {response.StatusCode} | Body: {json}");
                return fallbackMsg;
            }

            using var doc = JsonDocument.Parse(json);
            var reply = doc.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();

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