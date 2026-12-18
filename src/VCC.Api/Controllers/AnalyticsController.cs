using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VCC.Domain.Analytics;
using VCC.Infrastructure.Persistence;

namespace VCC.Api.Controllers;

[ApiController]
[Route("api/analytics")]
public class AnalyticsController(VccDbContext db) : ControllerBase
{
    [HttpPost("track")]
    public async Task<IActionResult> Track([FromBody] TrackReq req)
    {
        var vnNow = DateTime.UtcNow.AddHours(7);
        var today = vnNow.Date;
        var limitTime = DateTime.UtcNow.AddMinutes(-15);

        // Chống đếm trùng nếu khách F5 liên tục trong 15 phút ở cùng 1 trang
        var exists = await db.PageViews.AnyAsync(x =>
            x.VisitorId == req.VisitorId && x.Path == req.Path && x.CreatedAt >= limitTime);

        if (!exists)
        {
            db.PageViews.Add(new PageView
            {
                VisitorId = req.VisitorId,
                Path = req.Path,
                VisitedDate = today,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }
        return Ok(new { ok = true });
    }

    [HttpGet("daily")]
    public async Task<IActionResult> Daily([FromQuery] int days = 14)
    {
        var fromDate = DateTime.UtcNow.AddHours(7).Date.AddDays(-days + 1);
        var data = await db.PageViews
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
    public async Task<IActionResult> SendChat([FromBody] ChatSendReq req)
    {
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
        await db.SaveChangesAsync();
        return Ok(new { ok = true });
    }

    [HttpGet("chat/sessions")]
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

        // Đánh dấu đã đọc khi Admin mở xem
        var unread = await db.ChatMessages.Where(x => x.SessionId == sessionId && x.Sender == "Customer" && !x.IsRead).ToListAsync();
        if (unread.Count > 0)
        {
            unread.ForEach(x => x.IsRead = true);
            await db.SaveChangesAsync();
        }

        return Ok(msgs);
    }
}

public record TrackReq(string VisitorId, string Path);
public record ChatSendReq(string SessionId, string Sender, string Message, string? CustomerName, string? CustomerPhone);
public class DailyStatDto { public DateTime Date { get; set; } public int TotalViews { get; set; } public int UniqueVisitors { get; set; } }
public class ChatSessionDto { public string SessionId { get; set; } = ""; public string CustomerName { get; set; } = ""; public string CustomerPhone { get; set; } = ""; public string LastMessage { get; set; } = ""; public DateTime LastTime { get; set; } public int UnreadCount { get; set; } }
public class ChatMsgDto { public string Sender { get; set; } = ""; public string Message { get; set; } = ""; public DateTime CreatedAt { get; set; } }
