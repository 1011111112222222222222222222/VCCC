using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using VCC.Contracts.Identity;

namespace VCC.Web.Services;

/// <summary>Holds the JWT of the signed-in admin/customer for this circuit and persists it in protected local storage.</summary>
public class AuthSession(ProtectedLocalStorage store)
{
    private const string Key = "vcc_auth";
    public AuthResponse? Current { get; private set; }
    public bool Initialized { get; private set; }
    public event Action? Changed;

    public string? Token => Current is { } c && c.ExpiresAt > DateTime.UtcNow ? c.Token : null;
    public bool IsSignedIn => Token is not null;
    public string Role => Current?.Role ?? "";
    public bool IsStaff => IsSignedIn && (Role == Roles.Admin || Role == Roles.Manager || Role == Roles.Sale);
    public bool IsAdmin => IsSignedIn && Role == Roles.Admin;
    public bool IsAdminOrManager => IsSignedIn && (Role == Roles.Admin || Role == Roles.Manager);
    public bool IsCustomer => IsSignedIn && Role == Roles.Customer;

    /// <summary>Call from OnAfterRenderAsync (needs JS interop).</summary>
    public async Task InitAsync()
    {
        if (Initialized) return;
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
        await store.SetAsync(Key, r);
        Changed?.Invoke();
    }

    public async Task SignOutAsync()
    {
        Current = null;
        try { await store.DeleteAsync(Key); } catch { }
        Changed?.Invoke();
    }
}
