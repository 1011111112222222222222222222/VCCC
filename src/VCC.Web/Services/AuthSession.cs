using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.Http;
using VCC.Contracts.Identity;

namespace VCC.Web.Services;

/// <summary>Holds the JWT of the signed-in admin/customer for this circuit and persists it in protected local storage & fallback cookie.</summary>
public class AuthSession(ProtectedLocalStorage store, IHttpContextAccessor httpContextAccessor)
{
    private const string Key = "vcc_auth";
    public const string CookieName = "vcc_staff_auth";

    private AuthResponse? _current;
    public AuthResponse? Current
    {
        get
        {
            if (_current is { } c && c.ExpiresAt > DateTime.UtcNow) return c;
            var fromCookie = TryReadFromCookie();
            if (fromCookie is not null)
            {
                _current = fromCookie;
                Initialized = true;
            }
            return _current;
        }
        private set => _current = value;
    }

    public bool Initialized { get; private set; }
    public event Action? Changed;

    public string? Token => Current is { } c && c.ExpiresAt > DateTime.UtcNow ? c.Token : null;
    public bool IsSignedIn => Token is not null;
    public string Role => Current?.Role ?? "";
    public bool IsStaff => IsSignedIn && (Role == Roles.Admin || Role == Roles.Manager || Role == Roles.Sale);
    public bool IsAdmin => IsSignedIn && Role == Roles.Admin;
    public bool IsAdminOrManager => IsSignedIn && (Role == Roles.Admin || Role == Roles.Manager);
    public bool IsCustomer => IsSignedIn && Role == Roles.Customer;

    private AuthResponse? TryReadFromCookie()
    {
        try
        {
            var raw = httpContextAccessor.HttpContext?.Request.Cookies[CookieName];
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(raw));
            var auth = JsonSerializer.Deserialize<AuthResponse>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (auth is not null && auth.ExpiresAt > DateTime.UtcNow) return auth;
        }
        catch { }
        return null;
    }

    /// <summary>Call from OnAfterRenderAsync (needs JS interop).</summary>
    public async Task InitAsync()
    {
        if (Initialized && Current is not null) return;
        try
        {
            var r = await store.GetAsync<AuthResponse>(Key);
            if (r.Success && r.Value is { } v && v.ExpiresAt > DateTime.UtcNow) Current = v;
        }
        catch { /* corrupted / key rotated */ }
        Initialized = true;
        Changed?.Invoke();
    }

    public async Task SignInAsync(AuthResponse r)
    {
        Current = r; Initialized = true;
        try { await store.SetAsync(Key, r); } catch { }
        Changed?.Invoke();
    }

    public async Task SignOutAsync()
    {
        Current = null;
        try { await store.DeleteAsync(Key); } catch { }
        Changed?.Invoke();
    }
}