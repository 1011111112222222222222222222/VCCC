using VCC.Contracts.Common;
using VCC.Contracts.Communication;
using VCC.Web.Services;

namespace VCC.Web.Modules.Communication;

public class CommunicationApi(HttpClient http, AuthSession session) : ApiClientBase(http, session)
{
    public Task<ApiResult<object>> SubmitContactAsync(ContactRequest r) => PostAsync<object>("api/communication/contact", r);
    public Task<ApiResult<PagedResult<ContactMessageDto>>> MessagesAsync(string? status, int page, int pageSize) =>
        GetAsync<PagedResult<ContactMessageDto>>("api/communication/messages" + Qs(("status", status), ("page", page), ("pageSize", pageSize)));
    public Task<ApiResult<object>> SetMessageStatusAsync(string id, string status) =>
        SendAsync<object>(HttpMethod.Patch, $"api/communication/messages/{Uri.EscapeDataString(id)}/status", new UpdateMessageStatusRequest { Status = status });
    public Task<ApiResult<PagedResult<EmailLogDto>>> EmailLogsAsync(string? status, string? eventType, int page, int pageSize) =>
        GetAsync<PagedResult<EmailLogDto>>("api/communication/email-logs" + Qs(("status", status), ("eventType", eventType), ("page", page), ("pageSize", pageSize)));
    public Task<ApiResult<object>> TrackVisitAsync(string visitorId, string path) =>
        PostAsync<object>("api/analytics/track", new { VisitorId = visitorId, Path = path });

    public Task<ApiResult<List<RecentVisitDto>>> RecentVisitsAsync(int take = 50) =>
        GetAsync<List<RecentVisitDto>>($"api/analytics/recent?take={take}");

    public Task<ApiResult<List<DailyStatDto>>> DailyStatsAsync(int days = 14) =>
        GetAsync<List<DailyStatDto>>($"api/analytics/daily?days={days}");

    public Task<ApiResult<ChatSendRes>> SendChatAsync(string sessionId, string sender, string message, string? name = null, string? phone = null) =>
        PostAsync<ChatSendRes>("api/analytics/chat/send", new { SessionId = sessionId, Sender = sender, Message = message, CustomerName = name, CustomerPhone = phone });

    public Task<ApiResult<List<ChatSessionDto>>> ChatSessionsAsync() =>
        GetAsync<List<ChatSessionDto>>("api/analytics/chat/sessions");

    public Task<ApiResult<List<ChatMsgDto>>> ChatMessagesAsync(string sessionId) =>
        GetAsync<List<ChatMsgDto>>($"api/analytics/chat/{Uri.EscapeDataString(sessionId)}");

    public class RecentVisitDto { public string Id { get; set; } = ""; public string VisitorId { get; set; } = ""; public string Path { get; set; } = ""; public string IpAddress { get; set; } = ""; public string UserAgent { get; set; } = ""; public DateTime VisitedAtVn { get; set; } }

    public class DailyStatDto
    {
        public DateTime Date { get; set; }
        public int TotalViews { get; set; }
        public int UniqueVisitors { get; set; }
    }

    public class ChatSessionDto
    {
        public string SessionId { get; set; } = "";
        public string CustomerName { get; set; } = "";
        public string CustomerPhone { get; set; } = "";
        public string LastMessage { get; set; } = "";
        public DateTime LastTime { get; set; }
        public int UnreadCount { get; set; }
    }

    public class ChatMsgDto
    {
        public string Sender { get; set; } = "";
        public string Message { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }

    public class ChatSendRes
    {
        public bool Ok { get; set; }
        public string? BotReply { get; set; }
    }
}