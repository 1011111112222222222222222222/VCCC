using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VCC.Application.Common;
using VCC.Application.Communication;
using VCC.Contracts.Common;
using VCC.Contracts.Communication;
using VCC.Contracts.Identity;

namespace VCC.Api.Controllers;

[ApiController, Route("api/communication")]
public class ContactController(IDispatcher bus) : ControllerBase
{
    [HttpPost("contact"), AllowAnonymous]
    public async Task<IActionResult> Submit(ContactRequest r, CancellationToken ct)
    { await bus.Send(new SubmitContactCommand(r), ct); return Ok(new { message = "ok" }); }

    [HttpGet("messages"), Authorize(Roles = Roles.Staff)]
    public Task<PagedResult<ContactMessageDto>> List([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => bus.Query(new ListContactMessagesQuery(status, page, pageSize), ct);

    [HttpPatch("messages/{id}/status"), Authorize(Roles = Roles.Staff)]
    public async Task<IActionResult> SetStatus(string id, UpdateMessageStatusRequest r, CancellationToken ct)
    {
        await bus.Send(new SetContactStatusCommand(id, r.Status), ct); 
        return NoContent(); 
    }

    [HttpGet("email-logs"), Authorize(Roles = Roles.AdminOrManager)]
    public Task<PagedResult<EmailLogDto>> EmailLogs([FromQuery] string? status, [FromQuery] string? eventType, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => bus.Query(new ListEmailLogsQuery(status, eventType, page, pageSize), ct);

}
