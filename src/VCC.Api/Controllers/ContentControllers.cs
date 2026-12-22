using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VCC.Application.Common;
using VCC.Application.Content;
using VCC.Contracts.Content;
using VCC.Contracts.Identity;

namespace VCC.Api.Controllers;

[ApiController, Route("api/content/settings")]
public class SiteSettingsController(IDispatcher bus) : ControllerBase
{
    [HttpGet, AllowAnonymous]
    public Task<SiteSettingsDto> Get(CancellationToken ct) => bus.Query(new GetSiteSettingsQuery(), ct);

    [HttpPut, Authorize(Roles = Roles.AdminOrManager)]
    public Task<SiteSettingsDto> Update(UpdateSiteSettingsRequest r, CancellationToken ct) => bus.Send(new UpdateSiteSettingsCommand(r.Content), ct);
}
