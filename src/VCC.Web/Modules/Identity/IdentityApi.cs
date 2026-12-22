using VCC.Contracts.Identity;
using VCC.Web.Services;

namespace VCC.Web.Modules.Identity;

public class IdentityApi(HttpClient http, AuthSession session) : ApiClientBase(http, session)
{
    public Task<ApiResult<AuthResponse>> AdminLoginAsync(LoginRequest r) => PostAsync<AuthResponse>("api/identity/admin/login", r);
    public Task<ApiResult<List<AdminAccountDto>>> AdminAccountsAsync() => GetAsync<List<AdminAccountDto>>("api/identity/admin/accounts");
    public Task<ApiResult<AdminAccountDto>> CreateAdminAsync(CreateAdminRequest r) => PostAsync<AdminAccountDto>("api/identity/admin/accounts", r);
    public Task<ApiResult<object>> SetAdminActiveAsync(string id, bool active) => SendAsync<object>(HttpMethod.Patch, $"api/identity/admin/accounts/{id}/active?value={active.ToString().ToLowerInvariant()}");
    public Task<ApiResult<object>> ResetAdminPasswordAsync(string id, string newPassword) => PutAsync<object>($"api/identity/admin/accounts/{id}/password", new ResetPasswordRequest { NewPassword = newPassword });

    public Task<ApiResult<AuthResponse>> CustomerLoginAsync(LoginRequest r) => PostAsync<AuthResponse>("api/identity/customer/login", r);
    public Task<ApiResult<AuthResponse>> RegisterAsync(RegisterRequest r) => PostAsync<AuthResponse>("api/identity/customer/register", r);
}