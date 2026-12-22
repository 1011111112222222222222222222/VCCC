using Microsoft.Extensions.Options;
using System;
using System.Net;
using System.Net.Mail;
using VCC.Application.Common;
using VCC.Contracts.Communication;
using DomainEmailLog = VCC.Domain.Communication.EmailLog;

namespace VCC.Api.Modules.Communication;

public class SmtpSettings
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromName { get; set; } = "Vietcold Chain (VCC)";
    public string FromEmail { get; set; } = "hello@vietcoldchain.vn";
    public List<string> AdminNotifyEmails { get; set; } = new();
}

public interface IContactEmailService
{
    Task<(bool Ok, string? Error)> ProcessContactEmailsAsync(ContactRequest req, string resolvedSubject, CancellationToken ct = default);
}
/*Hàm này thấy cần thiết  thì mới phải  mở tùy nghiệp vụ  */

public class ContactEmailService(IOptions<SmtpSettings> options, IWriteDbContext db) : IContactEmailService
{
    private readonly SmtpSettings _smtp = options.Value;

    public async Task<(bool Ok, string? Error)> ProcessContactEmailsAsync(ContactRequest req, string resolvedSubject, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_smtp.Host) || _smtp.AdminNotifyEmails.Count == 0)
        {
            const string cfgErr = "Chưa cấu hình SmtpSettings hoặc AdminNotifyEmails.";
            AddLog("contact_admin", string.Join(", ", _smtp.AdminNotifyEmails), $"[VCC Contact] {resolvedSubject} - {req.Name}", cfgErr);
            await db.SaveChangesAsync(ct);
            return (false, cfgErr);
        }

        var adminSubject = $"[VCC Contact] {resolvedSubject} - {req.Name}";
        var adminRecipients = _smtp.AdminNotifyEmails.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToList();

        // 1. Gửi email thông báo cho bộ phận kinh doanh / quản trị
        var (adminOk, adminErr) = await SendSingleAsync(
            toList: adminRecipients,
            subject: adminSubject,
            htmlBody: BuildAdminHtml(req, resolvedSubject),
            replyToEmail: req.Email,
            replyToName: req.Name,
            ct: ct);

        AddLog("contact_admin", string.Join(", ", adminRecipients), adminSubject, adminOk ? null : adminErr);

        // 2. Gửi email xác nhận tự động lại cho khách hàng
        var ackSubject = "Vietcold Chain (VCC) — Đã tiếp nhận yêu cầu liên hệ của bạn";
        var (ackOk, ackErr) = await SendSingleAsync(
            toList: [req.Email.Trim()],
            subject: ackSubject,
            htmlBody: BuildCustomerAckHtml(req, resolvedSubject),
            replyToEmail: _smtp.FromEmail,
            replyToName: _smtp.FromName,
            ct: ct);

        AddLog("contact_ack", req.Email.Trim(), ackSubject, ackOk ? null : ackErr);

        await db.SaveChangesAsync(ct);
        return (adminOk, adminErr);
    }

    private void AddLog(string eventType, string to, string subject, string? error)
    {
        var log = new DomainEmailLog { EventType = eventType, Template = eventType, To = to, Subject = subject };
        if (error is null) log.MarkSent();
        else log.MarkFailed(error);
        db.EmailLogs.Add(log);
    }

    private async Task<(bool Ok, string? Error)> SendSingleAsync(
        IEnumerable<string> toList,
        string subject,
        string htmlBody,
        string? replyToEmail,
        string? replyToName,
        CancellationToken ct)
    {
        try
        {
            using var msg = new MailMessage
            {
                From = new MailAddress(_smtp.FromEmail, _smtp.FromName),
                Subject = subject,
                Body = htmlBody,
                IsBodyHtml = true
            };

            foreach (var to in toList)
                msg.To.Add(to);

            if (!string.IsNullOrWhiteSpace(replyToEmail))
                msg.ReplyToList.Add(new MailAddress(replyToEmail.Trim(), replyToName));

            using var client = new SmtpClient(_smtp.Host, _smtp.Port)
            {
                EnableSsl = _smtp.EnableSsl,
                Credentials = new NetworkCredential(_smtp.Username, _smtp.Password)
            };

            await client.SendMailAsync(msg, ct);
            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static string BuildAdminHtml(ContactRequest req, string resolvedSubject)
    {
        var name = WebUtility.HtmlEncode(req.Name);
        var company = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(req.Company) ? "Cá nhân / Không khai báo" : req.Company);
        var email = WebUtility.HtmlEncode(req.Email);
        var phone = WebUtility.HtmlEncode(req.Phone);
        var subject = WebUtility.HtmlEncode(resolvedSubject);
        var message = WebUtility.HtmlEncode(req.Message).Replace("\n", "<br/>");
        var timeVn = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm");

        return $"""
        <div style="font-family:Segoe UI,Arial,sans-serif;max-width:620px;margin:0 auto;border:1px solid #e2e8f0;border-radius:12px;overflow:hidden;">
          <div style="background:#0f172a;color:#ffffff;padding:18px 24px;">
            <div style="font-size:11px;color:#fdba74;font-weight:700;text-transform:uppercase;">Vietcold Chain (VCC)</div>
            <h2 style="margin:6px 0 0;font-size:18px;">Yêu Cầu Liên Hệ & Báo Giá Mới</h2>
          </div>
          <div style="padding:22px 24px;color:#1e293b;font-size:14px;line-height:1.6;">
            <table style="width:100%;border-collapse:collapse;">
              <tr><td style="padding:6px 0;color:#64748b;width:165px;">Người liên hệ:</td><td style="padding:6px 0;font-weight:700;">{name}</td></tr>
              <tr><td style="padding:6px 0;color:#64748b;">Công ty / Đơn vị:</td><td style="padding:6px 0;">{company}</td></tr>
              <tr><td style="padding:6px 0;color:#64748b;">Email:</td><td style="padding:6px 0;"><a href="mailto:{email}">{email}</a></td></tr>
              <tr><td style="padding:6px 0;color:#64748b;">Điện thoại / WhatsApp:</td><td style="padding:6px 0;font-weight:700;color:#c2410c;">{phone}</td></tr>
              <tr><td style="padding:6px 0;color:#64748b;">Chủ đề:</td><td style="padding:6px 0;">{subject}</td></tr>
              <tr><td style="padding:6px 0;color:#64748b;">Thời gian gửi:</td><td style="padding:6px 0;">{timeVn} (GMT+7)</td></tr>
            </table>
            <div style="margin-top:16px;padding:14px 16px;background:#f8fafc;border-left:4px solid #ea580c;border-radius:8px;">
              <div style="font-size:11px;font-weight:700;color:#64748b;margin-bottom:6px;">NỘI DUNG CHI TIẾT</div>
              <div>{message}</div>
            </div>
          </div>
        </div>
        """;
    }

    private static string BuildCustomerAckHtml(ContactRequest req, string resolvedSubject)
    {
        var name = WebUtility.HtmlEncode(req.Name);
        var subject = WebUtility.HtmlEncode(resolvedSubject);
        var message = WebUtility.HtmlEncode(req.Message).Replace("\n", "<br/>");

        return $"""
        <div style="font-family:Segoe UI,Arial,sans-serif;max-width:600px;margin:0 auto;border:1px solid #e2e8f0;border-radius:12px;overflow:hidden;">
          <div style="background:#0f172a;color:#ffffff;padding:18px 24px;">
            <h2 style="margin:0;font-size:18px;">Cảm ơn bạn đã liên hệ Vietcold Chain (VCC)</h2>
          </div>
          <div style="padding:22px 24px;color:#1e293b;font-size:14px;line-height:1.65;">
            <p>Xin chào <strong>{name}</strong>,</p>
            <p>Chúng tôi đã tiếp nhận yêu cầu của bạn về chủ đề <strong>{subject}</strong>. Bộ phận kinh doanh và kỹ thuật của Vietcold Chain sẽ phản hồi trong vòng 24 giờ làm việc.</p>
            <div style="padding:12px 16px;background:#f8fafc;border-left:4px solid #ea580c;">
              <strong>Nội dung yêu cầu:</strong><br/>{message}
            </div>
            <p style="margin-top:16px;color:#475569;font-size:13px;">
              Hotline / WhatsApp: <strong>0963.543.039</strong><br/>
              Nhà máy &amp; Kho lạnh: Lô K1-K2-K3, Đường số 10, CCN Hải Sơn Đức Hòa Đông, Xã Mỹ Hạnh, Tỉnh Tây Ninh.
            </p>
          </div>
        </div>
        """;
    }
}