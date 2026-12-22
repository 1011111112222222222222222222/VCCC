using System.ComponentModel.DataAnnotations;

namespace VCC.Api.Modules.Communication;

public class ContactMessage
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Company { get; set; }

    [MaxLength(180)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(50)]
    public string Phone { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Subject { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Status { get; set; } = "new"; // new | processing | done | spam

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class EmailLog
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(60)]
    public string EventType { get; set; } = string.Empty; // contact_admin | contact_ack

    [MaxLength(250)]
    public string ToEmail { get; set; } = string.Empty;

    [MaxLength(300)]
    public string Subject { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Status { get; set; } = "sent"; // sent | failed

    public string? ErrorMessage { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}