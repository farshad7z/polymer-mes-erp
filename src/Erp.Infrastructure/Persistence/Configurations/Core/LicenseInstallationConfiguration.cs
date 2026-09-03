using Erp.Domain.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Core;

/// <summary>
/// تنظیمات نگاشت Entity «LicenseInstallation» — طبق سند ۱۴ (بخش ۴).
/// </summary>
public class LicenseInstallationConfiguration : IEntityTypeConfiguration<LicenseInstallation>
{
    public void Configure(EntityTypeBuilder<LicenseInstallation> builder)
    {
        builder.ToTable("LicenseInstallations", schema: "core");
        builder.HasKey(x => x.Id);

        // چرا Unique روی TenantId: رابطه ۱-به-۱ صریح — طبق طراحی سند ۱۴،
        // هر شرکت دقیقاً یک نصب فعال از نرم‌افزار دارد؛ این محدودیت از
        // ساخت تصادفی چند شناسه‌ی نصب برای یک شرکت (که گیج‌کننده و بی‌معنا
        // است) جلوگیری می‌کند.
        builder.HasIndex(x => x.TenantId)
            .IsUnique()
            .HasDatabaseName("UX_LicenseInstallations_TenantId");
    }
}