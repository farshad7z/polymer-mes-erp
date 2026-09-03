using Erp.Domain.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Persistence.Configurations.Core;

/// <summary>
/// تنظیمات نگاشت Entity «RefreshToken».
/// </summary>
/// <remarks>
/// چرا این Entity از TenantEntity ارث‌بری نمی‌کند (فقط AuditableEntity است):
/// یک RefreshToken مستقیماً به یک User وصل است، و User خودش TenantId دارد؛
/// تکرار TenantId روی این جدول هم افزونگی بی‌فایده بود — دسترسی به آن همیشه
/// از طریق UserId و سپس Join به User انجام می‌شود.
/// </remarks>
public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens", schema: "core");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TokenHash)
            .HasMaxLength(200)
            .IsRequired();

        // چرا Index روی UserId: پرتکرارترین Query این جدول «آیا این کاربر
        // توکن فعال دارد» یا «تمام توکن‌های این کاربر را باطل کن» است
        // (سناریوی ۴ سند ۲ — غیرفعال‌سازی کاربر).
        builder.HasIndex(x => x.UserId)
            .HasDatabaseName("IX_RefreshTokens_UserId");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.IsRevoked).IsRequired();
    }
}