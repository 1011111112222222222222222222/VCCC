namespace VCC.Contracts.Communication;

public class ContactRequest
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Phone { get; set; }
    public string? Company { get; set; }
    public string? Subject { get; set; }
    public string Message { get; set; } = "";
}

public class ContactMessageDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Phone { get; set; }
    public string? Company { get; set; }
    public string? Subject { get; set; }
    public string Message { get; set; } = "";
    public string Status { get; set; } = "unread";
    public DateTime CreatedAt { get; set; }
}

public class UpdateMessageStatusRequest
{
    /// <summary>unread | read | replied | archived</summary>
    public string Status { get; set; } = "read";
}

public class EmailLogDto
{
    public string Id { get; set; } = "";
    public string To { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Template { get; set; } = "";
    public string EventType { get; set; } = "";
    public string Status { get; set; } = "";
    public string? ProviderId { get; set; }
    public string? Error { get; set; }
    public DateTime CreatedAt { get; set; }
}
