using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VCC.Application.Common;
using VCC.Contracts.Communication;
using VCC.Domain.Communication;

namespace VCC.Application.Communication;

// ---------- send e-mail (used by Sales + Communication) ----------
public record SendEmailCommand(string To, string Subject, string Template, string EventType, string HtmlBody, object? Payload = null) : ICommand<Unit>;

public class SendEmailHandler(IWriteDbContext db, IEmailSender sender) : ICommandHandler<SendEmailCommand, Unit>
{
    public async Task<Unit> Handle(SendEmailCommand c, CancellationToken ct)
    {
        var log = new EmailLog
        {
            To = c.To, Subject = c.Subject, Template = c.Template, EventType = c.EventType,
            Payload = c.Payload is null ? null : JsonSerializer.Serialize(c.Payload)
        };
        db.EmailLogs.Add(log);
        await db.SaveChangesAsync(ct);

        var r = await sender.SendAsync(c.To, c.Subject, c.HtmlBody, ct);
        switch (r.Status)
        {
            case "sent": log.MarkSent(); break;
            case "skipped": log.MarkSkipped(r.Error ?? ""); break;
            default: log.MarkFailed(r.Error ?? "unknown error"); break;
        }
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

// ---------- contact form ----------
public record SubmitContactCommand(ContactRequest Request) : ICommand<Unit>;

public class SubmitContactHandler(IWriteDbContext db, IDispatcher dispatcher) : ICommandHandler<SubmitContactCommand, Unit>
{
    public async Task<Unit> Handle(SubmitContactCommand c, CancellationToken ct)
    {
        var r = c.Request;
        if (string.IsNullOrWhiteSpace(r.Name)) throw AppException.BadRequest("Vui lòng nhập họ tên.");
        if (string.IsNullOrWhiteSpace(r.Email) || !r.Email.Contains('@')) throw AppException.BadRequest("Email không hợp lệ.");
        if (string.IsNullOrWhiteSpace(r.Message) || r.Message.Length < 5) throw AppException.BadRequest("Nội dung quá ngắn.");
        if (r.Message.Length > 5000) throw AppException.BadRequest("Nội dung quá dài (tối đa 5000 ký tự).");

        var contact = new ContactMessage
        {
            Name = r.Name.Trim(),
            Email = r.Email.Trim(),
            Phone = r.Phone?.Trim(),
            Company = r.Company?.Trim(),
            Subject = r.Subject?.Trim(),
            Message = r.Message.Trim()
        };
        db.ContactMessages.Add(contact);
        await db.SaveChangesAsync(ct);

        await dispatcher.Send(new SendEmailCommand(contact.Email, "Vietcold Chain - Chúng tôi đã nhận được liên hệ của bạn", "contact_received", "contact.received",
            BuildContactEmail(contact)), ct);
        return Unit.Value;
    }

    private static string BuildContactEmail(ContactMessage m)
    {
        static string Text(string? value) => string.IsNullOrWhiteSpace(value) ? "—" : WebUtility.HtmlEncode(value);

        var sentAt = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm dd'/'MM'/'yyyy");
        var content = Text(m.Message).Replace("\n", "<br>");

        return $@"
<div style='max-width:680px;margin:auto;padding:24px;font-family:Arial,sans-serif;color:#1f2937'>
  <p>Xin chào <b>{Text(m.Name)}</b>,</p>
  <p>Vietcold Chain đã nhận được tin nhắn của bạn và sẽ phản hồi sớm nhất.</p>
  <h3>Nội dung yêu cầu</h3>
  <p><b>Thời gian gửi:</b> {sentAt}<br>
     <b>Chủ đề:</b> {Text(m.Subject)}<br>
     <b>Công ty:</b> {Text(m.Company)}<br>
     <b>Điện thoại:</b> {Text(m.Phone)}<br>
     <b>Email:</b> {Text(m.Email)}</p>
  <div style='background:#fff7ed;border-left:4px solid #ea6a1a;padding:12px 16px'>{content}</div>
  <p style='color:#64748b;font-size:12px'>Hotline: 0963543039 · Vietcold Chain (VCC)</p>
</div>";
    }
}

public record SetContactStatusCommand(string Id, string Status) : ICommand<Unit>;

public class SetContactStatusHandler(IWriteDbContext db) : ICommandHandler<SetContactStatusCommand, Unit>
{
    private static readonly string[] Allowed = { "unread", "read", "replied", "archived" };

    public async Task<Unit> Handle(SetContactStatusCommand c, CancellationToken ct)
    {
        if (!Allowed.Contains(c.Status)) throw AppException.BadRequest("Trạng thái không hợp lệ.");
        var m = await db.ContactMessages.FirstOrDefaultAsync(x => x.Id == c.Id, ct) ?? throw AppException.NotFound("Không tìm thấy tin nhắn.");
        m.Status = c.Status;
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
