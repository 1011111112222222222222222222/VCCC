using VCC.Contracts.Content;
using VCC.Web.Services;

namespace VCC.Web.Modules.Content;

public class ContentApi(HttpClient http, AuthSession session) : ApiClientBase(http, session)
{
    public Task<ApiResult<SiteSettingsDto>> GetAsync() => GetAsync<SiteSettingsDto>("api/content/settings");
    public Task<ApiResult<SiteSettingsDto>> UpdateAsync(string json) => PutAsync<SiteSettingsDto>("api/content/settings", new UpdateSiteSettingsRequest { Content = json });
}
