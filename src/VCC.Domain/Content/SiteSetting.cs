using VCC.Domain.Common;

namespace VCC.Domain.Content;

public class SiteSetting : IHasUpdatedAt
{
    public const string GlobalId = "global_cms";
    public string Id { get; set; } = GlobalId;
    public string Content { get; set; } = "{}";
    public DateTime UpdatedAt { get; set; }
}
