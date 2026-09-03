using Erp.Domain.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Core;

/// <summary>
/// تنظیمات نگاشت Entity «LicenseGrant» — Immutable Ledger لایسنس، طبق سند ۱۴ (بخش ۴).
/// </summary>
public class LicenseGrantConfiguration : IEntityTypeConfiguration<LicenseGrant>
{
    public void Configure(EntityTypeBuilder<LicenseGrant> builder)
    {
        builder.ToTable("LicenseGrants", schema: "core");
        builder.HasKey(x => x.Id);

        // چرا RawTokenText بدون MaxLength محدود (یا خیلی بزرگ): یک JWT با
        // Payload شامل چند claim، معمولاً چند صد کاراکتر است؛ برای اطمینان
        // از عدم truncate شدن یک توکن طولانی‌تر از حد انتظار در آینده
        // (مثلاً اگر feature flags بیشتری اضافه شود)، از یک نوع متنی بدون
        // محدودیت سخت‌گیرانه استفاده می‌شود.
        builder.Property(x => x.RawTokenText)
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.ValidatedPlan)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.RejectionReason)
            .HasMaxLength(500);

        // چرا Index ترکیبی روی (LicenseInstallationId, AppliedAt): گزارش
        // «تاریخچه لایسنس‌های این نصب، به ترتیب زمان» (سند ۱۴، بخش ۹) پرکاربردترین
        // Query این جدول است.
        builder.HasIndex(x => new { x.LicenseInstallationId, x.AppliedAt })
            .HasDatabaseName("IX_LicenseGrants_LicenseInstallationId_AppliedAt");

        // چرا Restrict (نه Cascade یا SetNull) روی حذف LicenseInstallation:
        // طبق قانون Immutable Ledger کل پروژه، این رکورد هرگز نباید به‌خاطر
        // حذف رکورد والدش، خودکار و بی‌سروصدا از بین برود — هرچند در عمل،
        // LicenseInstallation هم طبق طراحی هرگز حذف نمی‌شود.
        builder.HasOne<LicenseInstallation>()
            .WithMany()
            .HasForeignKey(x => x.LicenseInstallationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}