
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using VCC.Application.Common;

namespace VCC.Infrastructure.Email;

public class ResendEmailSender(
    HttpClient httpClient,
    IConfiguration cfg,
    ILogger<ResendEmailSender> log) : IEmailSender
{
    public async Task<EmailSendResult> SendAsync(
        string to,
        string subject,
        string htmlBody,
        CancellationToken ct)
    {
        var apiKey = cfg["RESEND_API_KEY"];
        var from = cfg["MAIL_FROM"];

        if (string.IsNullOrWhiteSpace(apiKey))
            return new("skipped", "RESEND_API_KEY chưa cấu hình.");

        if (string.IsNullOrWhiteSpace(from))
            return new("skipped", "MAIL_FROM chưa cấu hình.");

        if (string.IsNullOrWhiteSpace(to))
            return new("failed", "Email người nhận chưa được cung cấp.");

        try
        {
            var payload = new
            {
                from,
                to = new[] { to },
                subject,
                html = htmlBody
            };

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "emails"
            );

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", apiKey);

            request.Content = new StringContent(
                JsonSerializer.Serialize(payload),
                Encoding.UTF8,
                "application/json"
            );

            using var response = await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseContentRead,
                ct
            );

            var responseBody =
                await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                log.LogError(
                    "Resend API failed. Status: {StatusCode}. Response: {Response}",
                    (int)response.StatusCode,
                    responseBody
                );

                return new(
                    "failed",
                    $"Resend HTTP {(int)response.StatusCode}: {responseBody}"
                );
            }

            string? emailId = null;

            using (var json = JsonDocument.Parse(responseBody))
            {
                if (json.RootElement.TryGetProperty("id", out var id))
                    emailId = id.GetString();
            }

            log.LogInformation(
                "Resend accepted email. EmailId: {EmailId}",
                emailId
            );

            return new("sent", emailId);
        }
        catch (OperationCanceledException)
            when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Resend email sending failed.");

            return new("failed", ex.Message);
        }
    }
}
