namespace VCC.Contracts.Identity;

public class LoginRequest
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
}

public class RegisterRequest
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public string? Company { get; set; }
    public string? Address { get; set; }
}

public class AuthResponse
{
    public string Token { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    /// <summary>ADMIN | MANAGER | SALE | CUSTOMER</summary>
    public string Role { get; set; } = "";
}

public class AdminAccountDto
{
    public string Id { get; set; } = "";
    public string Email { get; set; } = "";
    public string Name { get; set; } = "";
    public string Role { get; set; } = "";
    public bool IsActive { get; set; }
    public int FailedAttempts { get; set; }
    public DateTime? LockedUntil { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateAdminRequest
{
    public string Email { get; set; } = "";
    public string Name { get; set; } = "";
    public string Password { get; set; } = "";
    public string Role { get; set; } = "SALE";
}

public class UserProfileDto
{
    public string Id { get; set; } = "";
    public string Email { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Company { get; set; }
    public string? TaxId { get; set; }
    public string? Phone { get; set; }
    public string? Country { get; set; }
    public string? Address { get; set; }
    public bool MarketingOptIn { get; set; }
}

public static class Roles
{
    public const string Admin = "ADMIN";
    public const string Manager = "MANAGER";
    public const string Sale = "SALE";
    public const string Customer = "CUSTOMER";
    public const string AdminOrManager = "ADMIN,MANAGER";
    public const string Staff = "ADMIN,MANAGER,SALE";
}
public class ResetPasswordRequest
{
    public string NewPassword { get; set; } = "";
}