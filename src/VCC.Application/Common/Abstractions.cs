using Microsoft.EntityFrameworkCore;
using VCC.Contracts.Identity;
using VCC.Domain.Catalog;
using VCC.Domain.Communication;
using VCC.Domain.Content;
using VCC.Domain.Identity;
using VCC.Domain.Sales;

namespace VCC.Application.Common;

/// <summary>READ side persistence port: IQueryable only, never tracked, cannot save.</summary>
public interface IReadDbContext
{
    IQueryable<AdminAccount> AdminAccounts { get; }
    IQueryable<User> Users { get; }
    IQueryable<Product> Products { get; }
    IQueryable<Order> Orders { get; }
    IQueryable<OrderItem> OrderItems { get; }
    IQueryable<SiteSetting> SiteSettings { get; }
    IQueryable<ContactMessage> ContactMessages { get; }
    IQueryable<EmailLog> EmailLogs { get; }
}

/// <summary>WRITE side persistence port (tracked aggregates + SaveChanges).</summary>
public interface IWriteDbContext
{
    DbSet<AdminAccount> AdminAccounts { get; }
    DbSet<User> Users { get; }
    DbSet<Product> Products { get; }
    DbSet<Order> Orders { get; }
    DbSet<OrderItem> OrderItems { get; }
    DbSet<SiteSetting> SiteSettings { get; }
    DbSet<ContactMessage> ContactMessages { get; }
    DbSet<EmailLog> EmailLogs { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

// ---- ports implemented by the Infrastructure layer ----
public interface IFieldCrypto
{
    string Encrypt(string plain);
    string Decrypt(string payload);
    string EmailIndex(string email);
    string[] EmailIndexCandidates(string email);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public interface ITokenService
{
    AuthResponse Create(string id, string name, string email, string role, bool isAdminAccount);
}

public record EmailSendResult(string Status, string? Error);

public interface IEmailSender
{
    Task<EmailSendResult> SendAsync(string to, string subject, string htmlBody, CancellationToken ct);
}
