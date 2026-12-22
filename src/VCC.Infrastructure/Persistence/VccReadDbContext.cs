using Microsoft.EntityFrameworkCore;
using VCC.Application.Common;
using VCC.Domain.Catalog;
using VCC.Domain.Communication;
using VCC.Domain.Content;
using VCC.Domain.Identity;
using VCC.Domain.Sales;

namespace VCC.Infrastructure.Persistence;

/// <summary>QUERY side: no change tracking, cannot save (used by query handlers).</summary>
public class VccReadDbContext(DbContextOptions<VccReadDbContext> options) : DbContext(options), IReadDbContext
{
    public IQueryable<AdminAccount> AdminAccounts => Set<AdminAccount>();
    public IQueryable<User> Users => Set<User>();
    public IQueryable<Product> Products => Set<Product>();
    public IQueryable<Order> Orders => Set<Order>();
    public IQueryable<OrderItem> OrderItems => Set<OrderItem>();
    public IQueryable<SiteSetting> SiteSettings => Set<SiteSetting>();
    public IQueryable<ContactMessage> ContactMessages => Set<ContactMessage>();
    public IQueryable<EmailLog> EmailLogs => Set<EmailLog>();

    protected override void OnModelCreating(ModelBuilder mb) => VccModel.Build(mb);
    protected override void ConfigureConventions(ModelConfigurationBuilder cb) => cb.Properties<DateTime>().HaveColumnType("datetime2(3)");

    public override int SaveChanges(bool acceptAllChangesOnSuccess) => throw new InvalidOperationException("Read context is read-only.");
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default) => throw new InvalidOperationException("Read context is read-only.");
}
