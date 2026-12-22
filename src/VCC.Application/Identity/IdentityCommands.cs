using Microsoft.EntityFrameworkCore;
using VCC.Application.Common;
using VCC.Contracts.Identity;
using VCC.Domain.Identity;

namespace VCC.Application.Identity;

// ---------- admin ----------
public record AdminLoginCommand(LoginRequest Request) : ICommand<AuthResponse>;

public class AdminLoginHandler(IWriteDbContext db, IFieldCrypto crypto, IPasswordHasher hasher, ITokenService tokens)
    : ICommandHandler<AdminLoginCommand, AuthResponse>
{
    private const int MaxFailed = 5;
    private static readonly TimeSpan LockTime = TimeSpan.FromMinutes(15);

    public async Task<AuthResponse> Handle(AdminLoginCommand c, CancellationToken ct)
    {
        const string bad = "Email hoặc mật khẩu không đúng.";
        var r = c.Request;
        if (string.IsNullOrWhiteSpace(r.Email) || string.IsNullOrEmpty(r.Password)) throw AppException.BadRequest(bad);

        var index = crypto.EmailIndex(r.Email);
        var accounts = await db.AdminAccounts.ToListAsync(ct);
        var acc = accounts.FirstOrDefault(a => a.EmailIndex == index) ?? throw AppException.Unauthorized(bad);

        var now = DateTime.UtcNow;
        if (!acc.IsActive) throw AppException.Forbidden("Tài khoản đã bị vô hiệu hóa.");
        if (acc.IsLocked(now)) throw AppException.Forbidden($"Tài khoản tạm khóa đến {acc.LockedUntil!.Value.ToLocalTime():HH:mm dd/MM/yyyy}.");

        if (!hasher.Verify(r.Password, acc.PasswordHash))
        {
            acc.RegisterFailedLogin(now, MaxFailed, LockTime);
            await db.SaveChangesAsync(ct);
            throw AppException.Unauthorized(bad);
        }

        acc.RegisterSuccessfulLogin(now);
        await db.SaveChangesAsync(ct);

        var email = crypto.Decrypt(acc.EmailEnc);
        var name = crypto.Decrypt(acc.NameEnc);
        return tokens.Create(acc.Id, string.IsNullOrEmpty(name) ? "Admin" : name, string.IsNullOrEmpty(email) ? r.Email.Trim() : email, acc.Role, true);
    }
}

public record CreateAdminAccountCommand(CreateAdminRequest Request) : ICommand<AdminAccountDto>;

public class CreateAdminAccountHandler(IWriteDbContext db, IFieldCrypto crypto, IPasswordHasher hasher)
    : ICommandHandler<CreateAdminAccountCommand, AdminAccountDto>
{
    private static readonly string[] ValidRoles = { Roles.Admin, Roles.Manager, Roles.Sale };

    public async Task<AdminAccountDto> Handle(CreateAdminAccountCommand c, CancellationToken ct)
    {
        var r = c.Request;
        if (string.IsNullOrWhiteSpace(r.Email) || !r.Email.Contains('@')) throw AppException.BadRequest("Email không hợp lệ.");
        if (string.IsNullOrWhiteSpace(r.Name)) throw AppException.BadRequest("Vui lòng nhập tên.");
        if ((r.Password ?? "").Length < 8) throw AppException.BadRequest("Mật khẩu tối thiểu 8 ký tự.");
        var role = r.Role?.ToUpperInvariant() ?? "";
        if (!ValidRoles.Contains(role)) throw AppException.BadRequest("Role không hợp lệ.");

        var index = crypto.EmailIndex(r.Email);
        if (await db.AdminAccounts.AnyAsync(a => a.EmailIndex == index, ct)) throw AppException.Conflict("Email đã tồn tại.");

        var acc = new AdminAccount
        {
            EmailIndex = index,
            EmailEnc = crypto.Encrypt(r.Email.Trim().ToLowerInvariant()),
            NameEnc = crypto.Encrypt(r.Name.Trim()),
            PasswordHash = hasher.Hash(r.Password!),
            Role = role
        };
        db.AdminAccounts.Add(acc);
        await db.SaveChangesAsync(ct);
        return new AdminAccountDto { Id = acc.Id, Email = r.Email.Trim().ToLowerInvariant(), Name = r.Name.Trim(), Role = role, IsActive = true, CreatedAt = acc.CreatedAt };
    }
}

public record SetAdminActiveCommand(string Id, bool Active) : ICommand<Unit>;

public class SetAdminActiveHandler(IWriteDbContext db) : ICommandHandler<SetAdminActiveCommand, Unit>
{
    public async Task<Unit> Handle(SetAdminActiveCommand c, CancellationToken ct)
    {
        var acc = await db.AdminAccounts.FirstOrDefaultAsync(a => a.Id == c.Id, ct) ?? throw AppException.NotFound("Không tìm thấy tài khoản.");
        acc.SetActive(c.Active);
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

public record ResetAdminPasswordCommand(string Id, string NewPassword) : ICommand<Unit>;

public class ResetAdminPasswordHandler(IWriteDbContext db, IPasswordHasher hasher)
    : ICommandHandler<ResetAdminPasswordCommand, Unit>
{
    public async Task<Unit> Handle(ResetAdminPasswordCommand c, CancellationToken ct)
    {
        if ((c.NewPassword ?? "").Length < 8) throw AppException.BadRequest("Mật khẩu tối thiểu 8 ký tự.");

        var acc = await db.AdminAccounts.FirstOrDefaultAsync(a => a.Id == c.Id, ct)
            ?? throw AppException.NotFound("Không tìm thấy tài khoản.");

        acc.PasswordHash = hasher.Hash(c.NewPassword!);
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

// ---------- customer ----------
public record CustomerRegisterCommand(RegisterRequest Request) : ICommand<AuthResponse>;

public class CustomerRegisterHandler(IWriteDbContext db, IPasswordHasher hasher, ITokenService tokens) : ICommandHandler<CustomerRegisterCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(CustomerRegisterCommand c, CancellationToken ct)
    {
        var r = c.Request;
        var email = (r.Email ?? "").Trim().ToLowerInvariant();
        if (!email.Contains('@')) throw AppException.BadRequest("Email không hợp lệ.");
        if (string.IsNullOrWhiteSpace(r.Name)) throw AppException.BadRequest("Vui lòng nhập họ tên.");
        if ((r.Password ?? "").Length < 8) throw AppException.BadRequest("Mật khẩu tối thiểu 8 ký tự.");
        if (await db.Users.AnyAsync(u => u.Email == email, ct)) throw AppException.Conflict("Email đã được đăng ký.");

        var u = new User { Email = email, Name = r.Name.Trim(), Phone = r.Phone, Company = r.Company, Address = r.Address, PasswordHash = hasher.Hash(r.Password!) };
        db.Users.Add(u);
        await db.SaveChangesAsync(ct);
        return tokens.Create(u.Id, u.Name, u.Email, u.Role, false);
    }
}

public record CustomerLoginCommand(LoginRequest Request, string? Ip) : ICommand<AuthResponse>;

public class CustomerLoginHandler(IWriteDbContext db, IPasswordHasher hasher, ITokenService tokens) : ICommandHandler<CustomerLoginCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(CustomerLoginCommand c, CancellationToken ct)
    {
        var email = (c.Request.Email ?? "").Trim().ToLowerInvariant();
        var u = await db.Users.FirstOrDefaultAsync(x => x.Email == email, ct);
        if (u is null || !hasher.Verify(c.Request.Password ?? "", u.PasswordHash)) throw AppException.Unauthorized("Email hoặc mật khẩu không đúng.");
        u.LastLoginAt = DateTime.UtcNow; u.LastLoginIp = c.Ip;
        await db.SaveChangesAsync(ct);
        return tokens.Create(u.Id, u.Name, u.Email, u.Role, false);
    }
}

public record UpdateCustomerProfileCommand(string UserId, UserProfileDto Profile) : ICommand<UserProfileDto>;

public class UpdateCustomerProfileHandler(IWriteDbContext db) : ICommandHandler<UpdateCustomerProfileCommand, UserProfileDto>
{
    public async Task<UserProfileDto> Handle(UpdateCustomerProfileCommand c, CancellationToken ct)
    {
        var u = await db.Users.FirstOrDefaultAsync(x => x.Id == c.UserId, ct) ?? throw AppException.NotFound("Không tìm thấy người dùng.");
        var p = c.Profile;
        if (string.IsNullOrWhiteSpace(p.Name)) throw AppException.BadRequest("Vui lòng nhập họ tên.");
        u.Name = p.Name.Trim(); u.Phone = p.Phone; u.Company = p.Company; u.TaxId = p.TaxId;
        u.Country = p.Country; u.Address = p.Address; u.MarketingOptIn = p.MarketingOptIn;
        await db.SaveChangesAsync(ct);
        return IdentityMapper.ToProfile(u);
    }
}

public static class IdentityMapper
{
    public static UserProfileDto ToProfile(User u) => new()
    {
        Id = u.Id,
        Email = u.Email,
        Name = u.Name,
        Company = u.Company,
        TaxId = u.TaxId,
        Phone = u.Phone,
        Country = u.Country,
        Address = u.Address,
        MarketingOptIn = u.MarketingOptIn
    };
}