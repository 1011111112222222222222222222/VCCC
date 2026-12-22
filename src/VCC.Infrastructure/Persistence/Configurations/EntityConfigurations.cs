using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VCC.Domain.Catalog;
using VCC.Domain.Communication;
using VCC.Domain.Content;
using VCC.Domain.Identity;
using VCC.Domain.Sales;

namespace VCC.Infrastructure.Persistence.Configurations;

// ===== Identity =====
public class AdminAccountConfig : IEntityTypeConfiguration<AdminAccount>
{
    public void Configure(EntityTypeBuilder<AdminAccount> b)
    {
        b.ToTable("admin_accounts", "dbo");
        b.HasKey(x => x.Id).HasName("admin_accounts_pkey");
        b.Property(x => x.Id).HasMaxLength(450);
        b.Property(x => x.EmailIndex).HasMaxLength(450).IsRequired();
        b.HasIndex(x => x.EmailIndex).IsUnique().HasDatabaseName("admin_accounts_emailIndex_key");
    }
}

public class UserConfig : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("users", "dbo");
        b.HasKey(x => x.Id).HasName("users_pkey");
        b.Property(x => x.Id).HasMaxLength(450);
        b.Property(x => x.Email).HasMaxLength(450).IsRequired();
        b.HasIndex(x => x.Email).IsUnique().HasDatabaseName("users_email_key");
    }
}

// ===== Catalog =====
public class ProductConfig : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.ToTable("products", "dbo");
        b.HasKey(x => x.Id).HasName("products_pkey");
        b.Property(x => x.Id).HasMaxLength(450);
        b.Property(x => x.Slug).HasMaxLength(450).IsRequired();
        b.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("products_slug_key");
        b.HasIndex(x => new { x.IsActive, x.Category, x.SortOrder }).HasDatabaseName("products_active_category_sort_idx");
        b.HasIndex(x => new { x.SortOrder, x.Category, x.TitleVi }).HasDatabaseName("products_sort_category_title_idx");
        b.HasIndex(x => x.TitleVi).HasDatabaseName("products_title_vi_idx");
        b.HasIndex(x => x.TitleEn).HasDatabaseName("products_title_en_idx");
    }
}

// ===== Sales =====
public class OrderConfig : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        b.ToTable("orders", "dbo");
        b.HasKey(x => x.Id).HasName("orders_pkey");
        b.Property(x => x.Id).HasMaxLength(450);
        b.Property(x => x.OrderNumber).HasMaxLength(450).IsRequired();
        b.Property(x => x.UserId).HasMaxLength(450);
        b.HasIndex(x => x.OrderNumber).IsUnique().HasDatabaseName("orders_orderNumber_key");
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull).HasConstraintName("orders_userId_fkey");
    }
}

public class OrderItemConfig : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> b)
    {
        b.ToTable("order_items", "dbo");
        b.HasKey(x => x.Id).HasName("order_items_pkey");
        b.Property(x => x.Id).HasMaxLength(450);
        b.Property(x => x.OrderId).HasMaxLength(450);
        b.Property(x => x.ProductId).HasMaxLength(450);
        b.HasOne(x => x.Order).WithMany(o => o.Items).HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("order_items_orderId_fkey");
        b.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.SetNull).HasConstraintName("order_items_productId_fkey");
    }
}

// ===== Content =====
public class SiteSettingConfig : IEntityTypeConfiguration<SiteSetting>
{
    public void Configure(EntityTypeBuilder<SiteSetting> b)
    {
        b.ToTable("site_settings", "dbo");
        b.HasKey(x => x.Id).HasName("site_settings_pkey");
        b.Property(x => x.Id).HasMaxLength(450);
    }
}

// ===== Communication =====
public class ContactMessageConfig : IEntityTypeConfiguration<ContactMessage>
{
    public void Configure(EntityTypeBuilder<ContactMessage> b)
    {
        b.ToTable("contact_messages", "dbo");
        b.HasKey(x => x.Id).HasName("contact_messages_pkey");
        b.Property(x => x.Id).HasMaxLength(450);
    }
}

public class EmailLogConfig : IEntityTypeConfiguration<EmailLog>
{
    public void Configure(EntityTypeBuilder<EmailLog> b)
    {
        b.ToTable("email_logs", "dbo");
        b.HasKey(x => x.Id).HasName("email_logs_pkey");
        b.Property(x => x.Id).HasMaxLength(450);
        b.Property(x => x.EventType).HasMaxLength(450);
        b.Property(x => x.Status).HasMaxLength(450);
        b.HasIndex(x => x.EventType).HasDatabaseName("email_logs_eventType_idx");
        b.HasIndex(x => x.Status).HasDatabaseName("email_logs_status_idx");
    }
}
