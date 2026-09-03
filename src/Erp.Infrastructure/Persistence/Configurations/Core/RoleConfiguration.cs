using Erp.Domain.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Core;

/// <summary>
/// تنظیمات نگاشت Entity «Role» — نقش‌های دلخواه هر شرکت.
/// </summary>
public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("Roles", schema: "core");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .HasMaxLength(100)
            .IsRequired();

        // چرا Unique روی (TenantId, Name): طبق قانون یکتایی چندمستأجری سند ۱
        // (بخش ۱۰) — دو نقش با نام یکسان («مدیر تولید») در دو شرکت مختلف
        // کاملاً مجاز است، ولی دو نقش با نام یکسان در همان یک شرکت، سردرگمی
        // مستقیم برای Admin هنگام تخصیص نقش به کاربر ایجاد می‌کند.
        builder.HasIndex(x => new { x.TenantId, x.Name })
            .IsUnique()
            .HasDatabaseName("UX_Roles_TenantId_Name");

        builder.Property(x => x.IsSystemRole)
            .IsRequired();
    }
}