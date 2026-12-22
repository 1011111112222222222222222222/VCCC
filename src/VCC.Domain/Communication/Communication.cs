using VCC.Domain.Common;

namespace VCC.Domain.Communication;

public class ContactMessage : IHasCreatedAt
{
    public string Id { get; set; } = IdGenerator.NewId();
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Phone { get; set; }
    public string? Company { get; set; }
    public string? Subject { get; set; }
    public string Message { get; set; } = "";
    public string Status { get; set; } = "unread";
    public DateTime CreatedAt { get; set; }
}

public class EmailLog : IHasCreatedAt, IHasUpdatedAt
{
    public string Id { get; set; } = IdGenerator.NewId();
    public string To { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Template { get; set; } = "";
    public string EventType { get; set; } = "";
    public string Status { get; set; } = "queued";
    public string? ProviderId { get; set; }
    public string? Error { get; set; }
    public string? Payload { get; set; } // JSON
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public void MarkSent() { Status = "sent"; Error = null; }
    public void MarkFailed(string error) { Status = "failed"; Error = error.Length > 500 ? error[..500] : error; }
    public void MarkSkipped(string reason) { Status = "skipped"; Error = reason; }
}
