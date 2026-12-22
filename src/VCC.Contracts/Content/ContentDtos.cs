namespace VCC.Contracts.Content;

public class SiteSettingsDto
{
    /// <summary>Raw JSON document of the CMS (site_settings.content)</summary>
    public string Content { get; set; } = "{}";
    public DateTime UpdatedAt { get; set; }
}

public class UpdateSiteSettingsRequest
{
    public string Content { get; set; } = "{}";
}
