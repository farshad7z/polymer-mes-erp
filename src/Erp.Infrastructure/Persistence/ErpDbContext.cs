using Erp.Application.Common.Interfaces;
using Erp.Domain.Common;
using Erp.Domain.Entities.Core;
using Erp.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Reflection;
using System.Data;

namespace Erp.Infrastructure.Persistence;

/// <summary>
/// نقطه‌ی واحد دسترسی به دیتابیس (PostgreSQL).
/// </summary>
/// <remarks>
/// طبق سند ۱ (بخش ۳)، این تنها جایی در کل پروژه است که واقعاً «EF Core» و
/// «PostgreSQL» را می‌شناسد — Domain و Application فقط به Interface های
/// انتزاعی (مثل ITenantProvider و IApplicationDbContext) وابسته‌اند.
///
/// چرا این کلاس IApplicationDbContext را پیاده‌سازی می‌کند (نه فقط DbContext
/// خام): تا Handler های Erp.Application بتوانند بدون نقض قانون رفرنس سند ۱
/// (بخش ۳)، مستقیم به عملیات دیتابیسی دسترسی داشته باشند — آن‌ها به
/// IApplicationDbContext (که در Application تعریف شده) وابسته می‌شوند، نه
/// مستقیم به این کلاس.
///
/// چرا Handler ها مستقیم از DbContext استفاده می‌کنند، نه یک لایه Repository
/// اضافه: طبق تصمیم معماری سند ۲ (بخش ۳)، EF Core خودش پیاده‌سازی الگوی
/// Repository + Unit of Work است.
/// </remarks>
public class ErpDbContext : DbContext, IApplicationDbContext, IUnitOfWork
{
    private readonly ITenantProvider _tenantProvider;

    public ErpDbContext(DbContextOptions<ErpDbContext> options, ITenantProvider tenantProvider)
        : base(options)
    {
        _tenantProvider = tenantProvider;
    }

    /// <summary>
    /// شناسه‌ی Tenant کاربر جاری — طبق سند ۲ (بخش ۴، مرحله ۴)، از JWT کاربر
    /// لاگین‌شده استخراج می‌شود (فعلاً از TemporaryTenantProvider که همیشه
    /// Guid.Empty برمی‌گرداند، تا Auth واقعی در فاز ۱ کامل شود).
    /// چرا این یک Property است، نه فراخوانی مستقیم _tenantProvider در فیلتر:
    /// خوانایی بیشتر در Query Filter های زیر.
    /// </summary>
    private Guid CurrentTenantId => _tenantProvider.GetCurrentTenantId();

    // --- DbSet های ماژول هسته (سند ۲) ---
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // --- DbSet های ماژول لایسنسینگ (سند ۱۴) ---
    public DbSet<LicenseInstallation> LicenseInstallations => Set<LicenseInstallation>();
    public DbSet<LicenseGrant> LicenseGrants => Set<LicenseGrant>();
    public DbSet<LicenseClockAnchor> LicenseClockAnchors => Set<LicenseClockAnchor>();

    // --- DbSet های ماژول انبار (سند ۳) ---
    public DbSet<UnitOfMeasure> UnitsOfMeasure => Set<UnitOfMeasure>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductUnitConversion> ProductUnitConversions => Set<ProductUnitConversion>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<PriceList> PriceLists => Set<PriceList>();
    public DbSet<PriceListItem> PriceListItems => Set<PriceListItem>();
    public DbSet<StorageLocation> StorageLocations => Set<StorageLocation>();
    public DbSet<UserWarehouseAccess> UserWarehouseAccesses => Set<UserWarehouseAccess>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // چرا ApplyConfigurationsFromAssembly: به‌جای نوشتن تنظیمات هر Entity
        // مستقیم در این متد (که با رشد پروژه به یک فایل غول‌پیکر و
        // غیرقابل‌نگهداری تبدیل می‌شد)، هر Entity تنظیمات خودش را در یک کلاس
        // IEntityTypeConfiguration جدا دارد (طبق سند ۱، بخش ۵) و این خط
        // همه‌شان را خودکار پیدا و اعمال می‌کند.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ErpDbContext).Assembly);

        ApplyGlobalQueryFilters(modelBuilder);

        base.OnModelCreating(modelBuilder);
    }

    /// <summary>
    /// اعمال فیلترهای سراسری «چندمستأجری» و «حذف منطقی» — به‌صورت ترکیبی
    /// (Combined)، نه Override‌شونده.
    /// </summary>
    /// <remarks>
    /// ⚠️ این متد مستقیماً پاسخی است به یک باگ واقعی که در بررسی کد این
    /// پروژه پیدا شد: اگر هر EntityConfiguration به‌صورت جداگانه
    /// `builder.HasQueryFilter(x => !x.IsDeleted)` بنویسد (که یک الگوی
    /// طبیعی و وسوسه‌کننده است)، این خط فیلتر TenantId که ممکن بود جای
    /// دیگری ست شده باشد را کاملاً Override و پاک می‌کند — چون در EF Core،
    /// هر Entity فقط یک HasQueryFilter می‌تواند داشته باشد؛ فراخوانی دوم،
    /// جایگزین اولی می‌شود، نه AND می‌شود. نتیجه: جداسازی چندمستأجری بی‌سروصدا
    /// از بین می‌رود و کاربر شرکت A می‌تواند داده‌ی شرکت B را ببیند.
    ///
    /// چرا این‌جا با Reflection پیاده می‌شود، نه با
    /// `modelBuilder.Entity&lt;TenantEntity&gt;()` مستقیم: آن روش نیاز دارد
    /// حداقل یک Entity واقعی از TenantEntity در مدل ثبت شده باشد، وگرنه
    /// Exception می‌دهد ("The entity type 'TenantEntity' was not found").
    /// این حلقه فقط روی Entity هایی که واقعاً در مدل حاضرند کار می‌کند — پس
    /// کاملاً مقاوم است، چه امروز فقط چند Entity داشته باشیم چه در آینده
    /// صدها Entity در ۱۴ ماژول مختلف اضافه شوند، بدون نیاز به تغییر این کد.
    /// </remarks>
    private void ApplyGlobalQueryFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;

            if (typeof(TenantEntity).IsAssignableFrom(clrType))
            {
                var method = SetTenantAndSoftDeleteFilterMethod.MakeGenericMethod(clrType);
                method.Invoke(this, new object[] { modelBuilder });
            }
            // چرا این شاخه‌ی جدید باید *قبل از* شاخه‌ی AuditableEntity ساده
            // چک شود (اصلاح این گفتگو، رفع مشکل #۱ Grok): UnitOfMeasure هم از
            // AuditableEntity ارث‌بری می‌کند هم INullableTenantEntity را
            // پیاده‌سازی می‌کند — اگر ترتیب else-if برعکس بود، شاخه‌ی عمومی‌تر
            // (فقط IsDeleted) اول می‌گرفتش و دیگر هرگز به شاخه‌ی صحیح (با شرط
            // OR روی TenantId) نمی‌رسید؛ این دقیقاً همان کلاس باگ «فیلتر
            // Override شده» است که قبلاً یک‌بار (بین TenantEntity و AuditableEntity) کشف و رفع کردیم.
            else if (typeof(INullableTenantEntity).IsAssignableFrom(clrType))
            {
                var method = SetNullableTenantAndSoftDeleteFilterMethod.MakeGenericMethod(clrType);
                method.Invoke(this, new object[] { modelBuilder });
            }
            else if (typeof(AuditableEntity).IsAssignableFrom(clrType))
            {
                var method = SetSoftDeleteFilterMethod.MakeGenericMethod(clrType);
                method.Invoke(this, new object[] { modelBuilder });
            }
        }
    }

    private static readonly MethodInfo SetNullableTenantAndSoftDeleteFilterMethod =
        typeof(ErpDbContext).GetMethod(
            nameof(SetNullableTenantAndSoftDeleteFilter),
            BindingFlags.NonPublic | BindingFlags.Instance)!;


    /// <summary>
    /// فیلتر ترکیبی برای Entity هایی مثل UnitOfMeasure: رکورد یا باید سراسری
    /// باشد (TenantId==null) یا متعلق به همین شرکت (TenantId==CurrentTenantId)
    /// — به‌علاوه چک همیشگی IsDeleted.
    /// </summary>
    private void SetNullableTenantAndSoftDeleteFilter<TEntity>(ModelBuilder modelBuilder)
        where TEntity : AuditableEntity, INullableTenantEntity
    {
        modelBuilder.Entity<TEntity>()
            .HasQueryFilter(e => !e.IsDeleted && (e.TenantId == null || e.TenantId == CurrentTenantId));
    }


    private static readonly MethodInfo SetTenantAndSoftDeleteFilterMethod =
        typeof(ErpDbContext).GetMethod(
            nameof(SetTenantAndSoftDeleteFilter),
            BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static readonly MethodInfo SetSoftDeleteFilterMethod =
        typeof(ErpDbContext).GetMethod(
            nameof(SetSoftDeleteFilter),
            BindingFlags.NonPublic | BindingFlags.Instance)!;

    private void SetTenantAndSoftDeleteFilter<TEntity>(ModelBuilder modelBuilder)
        where TEntity : TenantEntity
    {
        modelBuilder.Entity<TEntity>()
            .HasQueryFilter(e => !e.IsDeleted && e.TenantId == CurrentTenantId);
    }

    private void SetSoftDeleteFilter<TEntity>(ModelBuilder modelBuilder)
        where TEntity : AuditableEntity
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(e => !e.IsDeleted);
    }

    public Task<IDbContextTransaction> BeginTransactionAsync(
        IsolationLevel isolationLevel, CancellationToken cancellationToken = default)
        => Database.BeginTransactionAsync(isolationLevel, cancellationToken);

}