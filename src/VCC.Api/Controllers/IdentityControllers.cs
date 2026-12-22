using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VCC.Application.Common;
using VCC.Application.Identity;
using VCC.Contracts.Identity;

namespace VCC.Api.Controllers;

// Controllers are thin: map HTTP -> Command/Query -> dispatcher. No business logic here.

[ApiController, Route("api/identity/admin")]
public class AdminAuthController(IDispatcher bus) : ControllerBase
{
    [HttpPost("login"), AllowAnonymous]
    public Task<AuthResponse> Login(LoginRequest r, CancellationToken ct) => bus.Send(new AdminLoginCommand(r), ct);

    [HttpGet("accounts"), Authorize(Roles = Roles.Admin)]
    public Task<List<AdminAccountDto>> List(CancellationToken ct) => bus.Query(new ListAdminAccountsQuery(), ct);

    [HttpPost("accounts"), Authorize(Roles = Roles.Admin)]
    public Task<AdminAccountDto> Create(CreateAdminRequest r, CancellationToken ct) => bus.Send(new CreateAdminAccountCommand(r), ct);

    [HttpPatch("accounts/{id}/active"), Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> SetActive(string id, [FromQuery] bool value, CancellationToken ct)
    { await bus.Send(new SetAdminActiveCommand(id, value), ct); return NoContent(); }
    [HttpPut("accounts/{id}/password"), Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> ResetPassword(string id, ResetPasswordRequest r, CancellationToken ct)
    { await bus.Send(new ResetAdminPasswordCommand(id, r.NewPassword), ct); return NoContent(); }
}


[ApiController, Route("api/identity/customer")]
public class CustomerAuthController(IDispatcher bus) : ControllerBase
{
    private string UserId => User.FindFirst("sub")!.Value;

    [HttpPost("register"), AllowAnonymous]
    public Task<AuthResponse> Register(RegisterRequest r, CancellationToken ct) => bus.Send(new CustomerRegisterCommand(r), ct);

    [HttpPost("login"), AllowAnonymous]
    public Task<AuthResponse> Login(LoginRequest r, CancellationToken ct)
        => bus.Send(new CustomerLoginCommand(r, HttpContext.Connection.RemoteIpAddress?.ToString()), ct);

    [HttpGet("me"), Authorize(Roles = Roles.Customer)]
    public Task<UserProfileDto> Me(CancellationToken ct) => bus.Query(new GetCustomerProfileQuery(UserId), ct);

    [HttpPut("me"), Authorize(Roles = Roles.Customer)]
    public Task<UserProfileDto> Update(UserProfileDto p, CancellationToken ct) => bus.Send(new UpdateCustomerProfileCommand(UserId, p), ct);
}
