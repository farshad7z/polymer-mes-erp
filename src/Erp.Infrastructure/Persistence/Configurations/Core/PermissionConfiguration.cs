using Erp.Domain.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Core;

/// <summary>
/// تنظیمات نگاشت Entity «Permission» — قابلیت‌های ثابت و از‌قبل‌تعریف‌شده سیستم.
/// </summary>
/// <remarks>
/// چرا Unique سراسری روی Code (نه در سطح Tenant): برخلاف Role که TenantEntity
/// است، Permission یک Entity کاملاً سراسری است (طبق سند ۲، بخش ۵) — همه‌ی
/// شرکت‌ها دقیقاً همان مجموعه‌ی ثابت Permission ها را می‌بینند، چون این‌ها
/// متناظر با قابلیت‌های واقعی کد هستند، نه چیزی که هر شرکت خودش تعریف کند.
/// </remarks>
public class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("Permissions", schema: "core");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code)
            .HasMaxLength(100)
            .IsRequired();

        // چرا این کد باید سراسراً یکتا باشد: این رشته دقیقاً همان چیزی است
        // که در [Authorize(Policy = "...")] در کد C# استفاده می‌شود؛ دو
        // Permission با یک کد یکسان یعنی ابهام در اینکه کدام Policy واقعاً
        // اجرا می‌شود.
        builder.HasIndex(x => x.Code)
            .IsUnique()
            .HasDatabaseName("UX_Permissions_Code");

        builder.Property(x => x.Module)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.Description)
            .HasMaxLength(250)
            .IsRequired();
    }
}