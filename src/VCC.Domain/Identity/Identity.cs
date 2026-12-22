using VCC.Domain.Common;

namespace VCC.Domain.Identity;

public class AdminAccount : IHasCreatedAt, IHasUpdatedAt
{
    public string Id { get; set; } = IdGenerator.NewId();
    public string EmailIndex { get; set; } = "";
    public string EmailEnc { get; set; } = "";
    public string NameEnc { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "ADMIN";
    public bool IsActive { get; set; } = true;
    public int FailedAttempts { get; set; }
    public DateTime? LockedUntil { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // ---- domain behaviour ----
    public bool IsLocked(DateTime utcNow) => LockedUntil is { } u && u > utcNow;

    public void RegisterFailedLogin(DateTime utcNow, int maxAttempts, TimeSpan lockFor)
    {
        FailedAttempts++;
        if (FailedAttempts >= maxAttempts) { LockedUntil = utcNow.Add(lockFor); FailedAttempts = 0; }
    }

    public void RegisterSuccessfulLogin(DateTime utcNow) { FailedAttempts = 0; LockedUntil = null; LastLoginAt = utcNow; }

    public void SetActive(bool active)
    {
        IsActive = active;
        if (active) { FailedAttempts = 0; LockedUntil = null; }
    }
}

public class User : IHasCreatedAt, IHasUpdatedAt
{
    public string Id { get; set; } = IdGenerator.NewId();
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Company { get; set; }
    public string? TaxId { get; set; }
    public string? Phone { get; set; }
    public string? Country { get; set; } = "Vietnam";
    public string? Address { get; set; }
    public string Role { get; set; } = "CUSTOMER";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? EmailVerifiedAt { get; set; }
    public DateTime? EmailVerifyExpiry { get; set; }
    public string? EmailVerifyToken { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public string? LastLoginIp { get; set; }
    public bool MarketingOptIn { get; set; } = true;
    public DateTime? PasswordResetExpiry { get; set; }
    public string? PasswordResetToken { get; set; }
}
