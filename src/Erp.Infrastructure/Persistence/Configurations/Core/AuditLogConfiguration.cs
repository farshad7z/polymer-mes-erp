using Erp.Domain.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Core;

/// <summary>
/// تنظیمات نگاشت Entity «AuditLog».
/// </summary>
public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs", schema: "core");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EntityName)
            .HasMaxLength(100)
            .IsRequired();

        // چرا Index ترکیبی روی (EntityName, EntityId): پرتکرارترین Query این
        // جدول «تمام تاریخچه‌ی تغییرات یک رکورد خاص» است — مثلاً «همه‌ی
        // تغییرات این Product خاص را نشان بده» — بدون این Index، این Query
        // روی یک جدول بزرگ AuditLog بسیار کند می‌شود.
        builder.HasIndex(x => new { x.EntityName, x.EntityId })
            .HasDatabaseName("IX_AuditLogs_EntityName_EntityId");

        // چرا JSONB (نه text ساده): طبق مزیت PostgreSQL که در سند ۱ به‌عنوان
        // دلیل انتخاب این دیتابیس ذکر شد — امکان Query/Index واقعی روی
        // محتوای این JSON در آینده (مثلاً «همه تغییراتی که فیلد X را از
        // مقدار Y عوض کرده‌اند») بدون نیاز به Parse دستی در سطح برنامه.
        builder.Property(x => x.OldValuesJson).HasColumnType("jsonb");
        builder.Property(x => x.NewValuesJson).HasColumnType("jsonb");

        builder.Property(x => x.Action)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();
    }
}