using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using VCC.Application.Common;
using VCC.Contracts.Content;
using VCC.Domain.Content;

namespace VCC.Application.Content;

public static class SiteSettingsCache { public const string Key = "site_settings"; }

public static class SiteSettingsJson
{
    public static double Number(string json, string key, double fallback)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d)) return d;
        }
        catch (JsonException) { }
        return fallback;
    }
}

public record GetSiteSettingsQuery : IQuery<SiteSettingsDto>;

public class GetSiteSettingsHandler(IReadDbContext db, IMemoryCache cache) : IQueryHandler<GetSiteSettingsQuery, SiteSettingsDto>
{
    public async Task<SiteSettingsDto> Handle(GetSiteSettingsQuery q, CancellationToken ct)
    {
        var dto = await cache.GetOrCreateAsync(SiteSettingsCache.Key, async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60);
            var row = await db.SiteSettings.FirstOrDefaultAsync(x => x.Id == SiteSetting.GlobalId, ct);
            return new SiteSettingsDto { Content = row?.Content ?? "{}", UpdatedAt = row?.UpdatedAt ?? default };
        });
        return dto!;
    }
}
