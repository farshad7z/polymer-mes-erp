using Erp.Domain.Entities.Core;
using Erp.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Erp.Application.Common.Interfaces;

/// <summary>
/// یک Interface انتزاعی که فقط DbSet های لازم برای Handler ها را نشان
/// می‌دهد — بدون این‌که Erp.Application مجبور به شناختن خود ErpDbContext
/// (که در Erp.Infrastructure است) باشد.
/// </summary>
/// <remarks>
/// چرا این Interface لازم است (اصلاح یک اشتباه معماری): طبق قانون رفرنس
/// سند ۱ (بخش ۳)، Erp.Application هرگز نباید به Erp.Infrastructure رفرنس
/// داشته باشد. اما طبق تصمیم سند ۲ (بخش ۳)، Handler ها باید مستقیم از
/// DbContext استفاده کنند (بدون یک لایه Repository اضافه). این Interface
/// این دو اصل به‌ظاهر متناقض را آشتی می‌دهد: Handler ها به این Interface
/// (که در Application تعریف شده) وابسته‌اند، نه به خود کلاس ErpDbContext؛
/// خود ErpDbContext در Infrastructure این Interface را پیاده‌سازی می‌کند.
/// این دقیقاً همان الگوی Dependency Inversion Principle است که در کل این
/// پروژه (مثلاً ITenantProvider، IPasswordHasher) تکرار شده.
/// </remarks>
public interface IApplicationDbContext
{
    DbSet<Tenant> Tenants { get; }
    DbSet<Role> Roles { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<UserRole> UserRoles { get; }
    DbSet<User> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<LicenseInstallation> LicenseInstallations { get; }
    DbSet<LicenseGrant> LicenseGrants { get; }
    DbSet<LicenseClockAnchor> LicenseClockAnchors { get; }

    // --- DbSet های ماژول انبار (سند ۳) ---
    DbSet<UnitOfMeasure> UnitsOfMeasure { get; }
    DbSet<ProductCategory> ProductCategories { get; }
    DbSet<Product> Products { get; }
    DbSet<ProductUnitConversion> ProductUnitConversions { get; }
    DbSet<Warehouse> Warehouses { get; }
    DbSet<PriceList> PriceLists { get; }
    DbSet<PriceListItem> PriceListItems { get; }
    DbSet<StorageLocation> StorageLocations { get; }
    DbSet<UserWarehouseAccess> UserWarehouseAccesses { get; }
    DbSet<StockMovement> StockMovements { get; }

    /// <summary>
    /// چرا این متد لازم شد: طبق سناریوی Concurrency (این گفتگو)، برای
    /// خواندن/تنظیم مقدار xmin (توکن Concurrency PostgreSQL) روی یک
    /// Entity، به متد Entry نیاز داریم — که فقط روی خود DbContext (نه یک
    /// Interface دلخواه) تعریف شده. این امضا دقیقاً امضای متد Entry خود
    /// DbContext است، پس ErpDbContext (که از DbContext ارث‌بری می‌کند) این
    /// متد را رایگان و خودکار پیاده‌سازی می‌کند، بدون نیاز به کد اضافه در
    /// خودِ ErpDbContext.
    /// </summary>
    EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}