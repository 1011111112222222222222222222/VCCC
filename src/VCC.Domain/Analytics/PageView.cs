namespace VCC.Domain.Analytics;

public class PageView
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string VisitorId { get; set; } = "";
    public string Path { get; set; } = "/";
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime VisitedDate { get; set; } // Lưu theo ngày (UTC+7)
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
