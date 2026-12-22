using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using VCC.Application.Common;
using VCC.Contracts.Content;
using VCC.Domain.Content;

namespace VCC.Application.Content;

public record UpdateSiteSettingsCommand(string Json) : ICommand<SiteSettingsDto>;

public class UpdateSiteSettingsHandler(IWriteDbContext db, IMemoryCache cache) : ICommandHandler<UpdateSiteSettingsCommand, SiteSettingsDto>
{
    public async Task<SiteSettingsDto> Handle(UpdateSiteSettingsCommand c, CancellationToken ct)
    {
        try
        {
            using var doc = JsonDocument.Parse(c.Json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) throw AppException.BadRequest("Nội dung phải là JSON object.");
        }
        catch (JsonException) { throw AppException.BadRequest("Nội dung không phải JSON hợp lệ."); }

        var row = await db.SiteSettings.FirstOrDefaultAsync(x => x.Id == SiteSetting.GlobalId, ct);
        if (row is null) { row = new SiteSetting(); db.SiteSettings.Add(row); }
        row.Content = c.Json;
        await db.SaveChangesAsync(ct);
        cache.Remove(SiteSettingsCache.Key);
        return new SiteSettingsDto { Content = row.Content, UpdatedAt = row.UpdatedAt };
    }
}
