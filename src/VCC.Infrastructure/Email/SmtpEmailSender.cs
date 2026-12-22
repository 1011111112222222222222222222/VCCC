using System.Net;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using VCC.Application.Common;

namespace VCC.Infrastructure.Email;

public class SmtpEmailSender(IConfiguration cfg, ILogger<SmtpEmailSender> log) : IEmailSender
{
    public async Task<EmailSendResult> SendAsync(string to, string subject, string htmlBody, CancellationToken ct)
    {
        var resendApiKey = cfg["Resend:ApiKey"]?.Trim();
        if (string.IsNullOrWhiteSpace(resendApiKey)) resendApiKey = cfg["RESEND_API_KEY"]?.Trim();

        // 1. Ưu tiên gửi qua Resend HTTP API (hoạt động tốt trên Render, không bị chặn cổng)
        if (!string.IsNullOrWhiteSpace(resendApiKey))
        {
            return await SendViaResendAsync(resendApiKey, to, subject, htmlBody, ct);
        }

        // 2. Fallback về SMTP nếu chưa cấu hình Resend (dùng khi test local)
        var host = cfg["Smtp:Host"]?.Trim();
        if (string.IsNullOrWhiteSpace(host)) host = cfg["SMTP_HOST"]?.Trim();
        if (string.IsNullOrWhiteSpace(host)) return new("skipped", "Email (Resend/SMTP) chưa được cấu hình.");

        try
        {
            var user = cfg["Smtp:User"]?.Trim();
            if (string.IsNullOrWhiteSpace(user)) user = cfg["SMTP_USER"]?.Trim();
            var password = cfg["Smtp:Password"];
            if (string.IsNullOrWhiteSpace(password)) password = cfg["SMTP_PASS"];
            var from = cfg["Smtp:From"]?.Trim();
            if (string.IsNullOrWhiteSpace(from)) from = cfg["MAIL_FROM"]?.Trim();
            if (string.IsNullOrWhiteSpace(from)) from = "Vietcold Chain <no-reply@vietcoldchain.vn>";

            var port = cfg.GetValue("Smtp:Port", 587);
            if (cfg["SMTP_PORT"] is { } smtpPort && int.TryParse(smtpPort, out var envPort)) port = envPort;

            using var client = new SmtpClient(host, port)
            {
                EnableSsl = cfg.GetValue("Smtp:EnableSsl", true),
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
                Timeout = 5000
            };
            if (!string.IsNullOrWhiteSpace(user))
                client.Credentials = new NetworkCredential(user, password);

            using var msg = new MailMessage
            {
                From = ParseFromAddress(from),
                Subject = subject,
                Body = htmlBody,
                IsBodyHtml = true,
                BodyEncoding = Encoding.UTF8,
                SubjectEncoding = Encoding.UTF8
            };
            msg.To.Add(to);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

            await client.SendMailAsync(msg, timeoutCts.Token);
            return new("sent", null);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Send mail via SMTP failed to {To}", to);
            return new("failed", ex.Message);
        }
    }

    private async Task<EmailSendResult> SendViaResendAsync(string apiKey, string to, string subject, string htmlBody, CancellationToken ct)
    {
        try
        {
            var fromEmail = cfg["Resend:FromEmail"]?.Trim();
            if (string.IsNullOrWhiteSpace(fromEmail)) fromEmail = "onboarding@resend.dev";

            var fromName = cfg["Resend:FromName"]?.Trim();
            if (string.IsNullOrWhiteSpace(fromName)) fromName = "Vietcold Chain";

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            var payload = new
            {
                from = $"{fromName} <{fromEmail}>",
                to = new[] { to },
                subject = subject,
                html = htmlBody
            };

            var json = JsonSerializer.Serialize(payload);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");

            // Endpoint API gửi mail chính thức của Resend
            var resendEndpoint = string.Concat("https://", "api.", "resend.com", "/emails"); var response = await http.PostAsync(resendEndpoint, content, ct);
            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync(ct);
                log.LogWarning("Resend API failed ({StatusCode}) to {To}: {Error}", response.StatusCode, to, err);
                return new("failed", $"Resend API ({response.StatusCode}): {err}");
            }

            return new("sent", null);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Send mail via Resend failed to {To}", to);
            return new("failed", ex.Message);
        }   
    }

    private static MailAddress ParseFromAddress(string value)
    {
        try { return new MailAddress(value); }
        catch
        {
            return new MailAddress("no-reply@vietcoldchain.vn", "Vietcold Chain (VCC)");
        }
    }
}
