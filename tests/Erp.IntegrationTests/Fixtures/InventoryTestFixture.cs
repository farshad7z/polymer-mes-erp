using Erp.Application;
using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Interfaces;
using Erp.Domain.Entities.Core;
using Erp.Domain.Entities.Inventory;
using Erp.Domain.ValueObjects;
using Erp.Infrastructure.Persistence;
using Erp.Infrastructure.Persistence.Interceptors;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Erp.IntegrationTests.Fixtures;

/// <summary>
/// فیکسچر (Fixture) یکپارچه‌سازی برای تست‌های ماژول انبار — یک محیط تست ایزوله
/// با PostgreSQL واقعی در Docker.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۱، بخش ۱ (معماری تست‌ها) و سند ۳ (ماژول انبار و موجودی):</b></para>
/// <para><b>۱. چرا PostgreSQL واقعی (نه In-Memory Provider)؟</b></para>
/// طبق سند ۱ (بخش ۱): «In-Memory Provider رد شد چون رفتارش با PostgreSQL واقعی فرق دارد».
/// این فیکسچر دقیقاً همان دلیلی را پیاده‌سازی می‌کند که استفاده از In-Memory Provider را
/// برای تست‌های Integration غیرقابل‌اعتماد می‌سازد، به‌ویژه برای سناریوهایی مانند:
/// <list type="bullet">
/// <item><b>سطح ایزوله‌سازی Serializable:</b> یک قابلیت واقعی موتور PostgreSQL است که
/// In-Memory Provider قادر به شبیه‌سازی آن نیست.</item>
/// <item><b>Unique Constraints و Foreign Keys:</b> رفتار واقعی دیتابیس در اعمال
/// محدودیت‌ها با In-Memory متفاوت است.</item>
/// <item><b>Transaction Isolation و Concurrency:</b> سناریوهای هم‌زمانی (Race Conditions)
/// فقط در یک دیتابیس واقعی قابل‌تست هستند.</item>
/// </list>
/// <para/>
/// <b>۲. معماری فیکسچر (Testcontainers):</b>
/// از کتابخانهٔ <see cref="Testcontainers"/> برای مدیریت چرخه‌ی حیات یک کانتینر
/// PostgreSQL در Docker استفاده می‌شود. این رویکرد مزایای زیر را دارد:
/// <list type="bullet">
/// <item><b>ایزوله‌سازی کامل:</b> هر تست در یک دیتابیس تمیز اجرا می‌شود.</item>
/// <item><b>قابلیت تکرار (Repeatability):</b> نتایج تست‌ها در محیط‌های مختلف یکسان است.</item>
/// <item><b>بدون وابستگی به محیط توسعه:</b> نیازی به PostgreSQL نصب‌شده روی سیستم نیست.</item>
/// </list>
/// <para/>
/// <b>۳. چرخه‌ی حیات (Lifecycle):</b>
/// <list type="number">
/// <item><see cref="InitializeAsync"/>: کانتینر Docker را راه‌اندازی کرده، DI Container را
/// پیکربندی، و داده‌های تستی را Seed می‌کند.</item>
/// <item>تست‌ها در این محیط اجرا می‌شوند.</item>
/// <item><see cref="DisposeAsync"/>: کانتینر را متوقف و منابع را آزاد می‌کند.</item>
/// </list>
/// <para/>
/// <b>۴. داده‌های تستی (Seed Data):</b>
/// <list type="bullet">
/// <item>یک واحد اندازه‌گیری سراسری («عدد»)</item>
/// <item>یک دسته‌بندی کالا («دسته تست»)</item>
/// <item>یک کالا (با SKU «TEST-SKU-001»)</item>
/// <item>یک انبار («انبار تست»)</item>
/// <item>یک کاربر تستی با دسترسی کامل به همهٔ انبارها</item>
/// <item>یک تراکنش موجودی اولیه (۱۰۰ واحد)</item>
/// </list>
/// </remarks>
public sealed class InventoryTestFixture : IAsyncLifetime
{
    // ================================================================
    // کانتینر PostgreSQL در Docker
    // ================================================================

    /// <summary>
    /// کانتینر PostgreSQL با ایمیج timescale/timescaledb که برای تست‌ها بالا آورده می‌شود.
    /// </summary>
    /// <remarks>
    /// <para><b>چرا TimescaleDB؟</b></para>
    /// طبق سند ۱، این همان ایمیج مورداستفاده در محیط توسعه است و تضمین می‌کند
    /// که رفتار دیتابیس در تست با محیط توسعه یکسان باشد. TimescaleDB یک افزونهٔ
    /// PostgreSQL برای داده‌های سری‌زمانی (Time-Series) است که در آینده برای
    /// ماژول‌های Telemetry و IoT استفاده خواهد شد.
    /// </remarks>
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("timescale/timescaledb:latest-pg18")
    .Build();

    // ================================================================
    // سرویس‌های عمومی (Public Services)
    // ================================================================

    /// <summary>
    /// ServiceProvider برای دسترسی به سرویس‌های ثبت‌شده در DI Container.
    /// </summary>
    /// <remarks>
    /// تست‌ها از این طریق به <see cref="ISender"/> (برای ارسال Commands/Queries)،
    /// <see cref="IApplicationDbContext"/> (برای دسترسی مستقیم به داده‌ها)
    /// و سایر سرویس‌های موردنیاز دسترسی پیدا می‌کنند.
    /// </remarks>
    public IServiceProvider ServiceProvider { get; private set; } = default!;

    /// <summary>
    /// شناسهٔ یکتای شرکت (Tenant) که برای همهٔ تست‌ها استفاده می‌شود.
    /// </summary>
    /// <remarks>
    /// این شناسه در زمان <see cref="InitializeAsync"/> به‌صورت تصادفی (Guid.NewGuid())
    /// تولید می‌شود و در تمام موجودیت‌های تستی به‌عنوان TenantId اعمال می‌گردد.
    /// </remarks>
    public Guid TestTenantId { get; private set; }

    /// <summary>
    /// شناسهٔ یکتای کاربر تستی که برای همهٔ تست‌ها استفاده می‌شود.
    /// </summary>
    /// <remarks>
    /// این شناسه در زمان <see cref="InitializeAsync"/> به‌صورت تصادفی (Guid.NewGuid())
    /// تولید می‌شود و به کاربر تستی اختصاص داده می‌شود.
    /// </remarks>
    public Guid TestUserId { get; private set; }

    /// <summary>
    /// شناسهٔ یکتای کالای تستی که برای همهٔ تست‌ها استفاده می‌شود.
    /// </summary>
    /// <remarks>
    /// این شناسه پس از Seed شدن کالای تستی در <see cref="TestProductId"/> ذخیره می‌شود.
    /// تست‌ها می‌توانند از این شناسه برای ارجاع به کالا در Commands/Queries استفاده کنند.
    /// </remarks>
    public Guid TestProductId { get; private set; }

    /// <summary>
    /// شناسهٔ یکتای انبار تستی که برای همهٔ تست‌ها استفاده می‌شود.
    /// </summary>
    /// <remarks>
    /// این شناسه پس از Seed شدن انبار تستی در <see cref="TestWarehouseId"/> ذخیره می‌شود.
    /// تست‌ها می‌توانند از این شناسه برای ارجاع به انبار در Commands/Queries استفاده کنند.
    /// </remarks>
    public Guid TestWarehouseId { get; private set; }


    /// <summary>
    /// چرا این افشا شده (طبق نیاز تست‌های جدید Resource Access): تست‌های
    /// بالا نیاز دارند یک DI Container کاملاً مستقل (با یک کاربر متفاوت)
    /// بسازند که به همان دیتابیس Testcontainers متصل شود — بدون این
    /// ConnectionString، امکان اتصال دوم به همان دیتابیس تست وجود نداشت.
    /// </summary>
    public string ConnectionString => _container.GetConnectionString();

    // ================================================================
    // پیاده‌سازی IAsyncLifetime
    // ================================================================

    /// <summary>
    /// راه‌اندازی فیکسچر — شامل بالا آوردن کانتینر Docker، پیکربندی DI، و Seed کردن داده‌ها.
    /// </summary>
    /// <remarks>
    /// <para><b>جریان اجرا:</b></para>
    /// <list type="number">
    /// <item>شروع کانتینر PostgreSQL در Docker.</item>
    /// <item>پیکربندی <see cref="ServiceCollection"/> و ثبت سرویس‌های موردنیاز.</item>
    /// <item>تولید شناسه‌های تصادفی برای TenantId و UserId.</item>
    /// <item>Seed کردن داده‌های پایه (واحد، دسته‌بندی، کالا، انبار، کاربر، موجودی اولیه).</item>
    /// </list>
    /// <para/>
    /// <b>سناریوهای خطا:</b>
    /// <list type="bullet">
    /// <item><b>Docker در حال اجرا نیست:</b> <see cref="TestcontainersException"/> پرتاب می‌شود
    /// (کانتینر نمی‌تواند شروع شود).</item>
    /// <item><b>خطا در Migration:</b> <see cref="DbUpdateException"/> یا <see cref="NpgsqlException"/>
    /// پرتاب می‌شود (اگر اسکریپت‌های Migration با دیتابیس سازگار نباشند).</item>
    /// <item><b>خطا در Seed داده:</b> <see cref="DbUpdateException"/> (مثلاً نقض Constraint) پرتاب می‌شود.</item>
    /// </list>
    /// </remarks>
    public async Task InitializeAsync()
    {
        // ================================================================
        // مرحله ۱: راه‌اندازی کانتینر PostgreSQL
        // ================================================================
        await _container.StartAsync();

        // ================================================================
        // مرحله ۲: پیکربندی DI Container
        // ================================================================
        var services = new ServiceCollection();

        // --------------------------------------------
        // ۲-۱: DbContext و سرویس‌های دسترسی به داده
        // --------------------------------------------
        services.AddDbContext<ErpDbContext>(options =>
            options.UseNpgsql(_container.GetConnectionString()));

        services.AddScoped<IApplicationDbContext>(sp =>
            sp.GetRequiredService<ErpDbContext>());

        services.AddScoped<IUnitOfWork>(sp =>
            sp.GetRequiredService<ErpDbContext>());

        services.AddScoped<AuditableEntitySaveChangesInterceptor>();

        // --------------------------------------------
        // ۲-۲: سرویس‌های زیرساختی (Fake Implementations)
        // --------------------------------------------
        // چرا FakeTenantProvider/FakeCurrentUserService (نه پیاده‌سازی واقعی JWT):
        // طبق اصل تست Integration متمرکز — این تست باید فقط منطق موجودی/Concurrency
        // را بسنجد، نه زیرساخت احراز هویت. مقادیر ثابت TestTenantId/TestUserId
        // این تمرکز را حفظ می‌کند و تست را از وابستگی‌های خارجی (مانند JWT)
        // بی‌نیاز می‌سازد.
        services.AddScoped<ITenantProvider>(_ =>
            new FakeTenantProvider(TestTenantId));

        services.AddScoped<ICurrentUserService>(_ =>
            new FakeCurrentUserService(TestUserId));

        // --------------------------------------------
        // ۲-۳: سرویس‌های Business (Resource Access)
        // --------------------------------------------
        services.AddScoped<IResourceAccessChecker,
            Erp.Infrastructure.Services.ResourceAccessChecker>();

        // --------------------------------------------
        // ۲-۴: MediatR با TransactionBehavior
        // --------------------------------------------
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(
                typeof(ApplicationAssemblyMarker).Assembly);

            // افزودن TransactionBehavior برای مدیریت تراکنش‌ها و Concurrency
            cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
        });

        // --------------------------------------------
        // ۲-۵: ساخت ServiceProvider
        // --------------------------------------------
        ServiceProvider = services.BuildServiceProvider();

        // ================================================================
        // مرحله ۳: تولید شناسه‌های تست (TenantId, UserId)
        // ================================================================
        TestTenantId = Guid.NewGuid();
        TestUserId = Guid.NewGuid();

        // ================================================================
        // مرحله ۴: Seed کردن داده‌های تستی
        // ================================================================
        await SeedTestDataAsync();
    }

    /// <summary>
    /// پاک‌سازی منابع — شامل توقف کانتینر PostgreSQL و آزادسازی منابع.
    /// </summary>
    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }

    // ================================================================
    // متدهای کمکی (Helper Methods)
    // ================================================================

    /// <summary>
    /// Seed کردن داده‌های پایه برای تست‌های موجودی.
    /// </summary>
    /// <remarks>
    /// <para><b>داده‌های ایجادشده:</b></para>
    /// <list type="bullet">
    /// <item><b>واحد اندازه‌گیری سراسری:</b> «عدد» (pcs) از نوع Count</item>
    /// <item><b>دسته‌بندی کالا:</b> «دسته تست» (با TenantId = TestTenantId)</item>
    /// <item><b>کالا:</b> «کالای تستی» با SKU = «TEST-SKU-001»</item>
    /// <item><b>انبار:</b> «انبار تست» با Code = «TEST-WH»</item>
    /// <item><b>کاربر تستی:</b> «test.user» با دسترسی کامل به همهٔ انبارها</item>
    /// <item><b>موجودی اولیه:</b> ۱۰۰ واحد با ReferenceType.Manual و MovementType.In</item>
    /// </list>
    /// <para/>
    /// <b>چرا موجودی اولیه مستقیم ثبت می‌شود (نه از طریق AdjustStockCommand)؟</b>
    /// تا خود Setup تست به منطقی که قرار است تست شود وابسته نباشد. اگر از
    /// <see cref="AdjustStockCommand"/> استفاده می‌کردیم، هر خطا در آن Command
    /// باعث شکست Setup می‌شد و تشخیص اینکه مشکل از Setup است یا خود تست، دشوار می‌گردید.
    /// <para/>
    /// <b>چرا User.GrantAccessToAllWarehouses (نه UserWarehouseAccess جدا)؟</b>
    /// برای این تست، تمرکز روی <b>Concurrency خود موجودی</b> است، نه منطق
    /// Resource Access (که در اسناد ۲/۳ جداگانه تست شده است). ساده‌سازی این بخش،
    /// سیگنال-به-نویز (Signal-to-Noise) تست را بهتر می‌کند و از پیچیدگی غیرضروری
    /// در Setup جلوگیری می‌نماید.
    /// </remarks>
    private async Task SeedTestDataAsync()
    {
        using var scope = ServiceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ErpDbContext>();

        // ================================================================
        // مرحله ۱: اعمال Migration ها روی دیتابیس تست
        // ================================================================
        await dbContext.Database.MigrateAsync();

        // ================================================================
        // مرحله ۲: ایجاد موجودیت‌های پایه (واحد و دسته‌بندی)
        // ================================================================

        // واحد اندازه‌گیری سراسری (TenantId = null)
        var unit = UnitOfMeasure.CreateGlobal("عدد", "pcs", UnitType.Count);

        // دسته‌بندی اختصاصی شرکت جاری
        var category = ProductCategory.Create("دسته تست");
        category.TenantId = TestTenantId;

        dbContext.UnitsOfMeasure.Add(unit);
        dbContext.ProductCategories.Add(category);

        await dbContext.SaveChangesAsync();

        // ================================================================
        // مرحله ۳: ایجاد کالا و انبار
        // ================================================================

        var product = Product.Create(
            sku: "TEST-SKU-001",
            name: "کالای تستی",
            description: null,
            barcode: null,
            categoryId: category.Id,
            baseUnitOfMeasureId: unit.Id,
            costPrice: Money.Create(100, "IRR"),
            minimumStockLevel: 0);
        product.TenantId = TestTenantId;

        var warehouse = Warehouse.Create(
            name: "انبار تست",
            code: "TEST-WH",
            address: null);
        warehouse.TenantId = TestTenantId;

        // ================================================================
        // مرحله ۴: ایجاد کاربر تستی با دسترسی کامل به همهٔ انبارها
        // ================================================================

        var user = User.Create(
            username: "test.user",
            passwordHash: "irrelevant-hash",
            firstName: "Test",
            lastName: "User");
        user.TenantId = TestTenantId;
        user.GrantAccessToAllWarehouses(); // دسترسی کامل (برای ساده‌سازی تست)

        dbContext.Products.Add(product);
        dbContext.Warehouses.Add(warehouse);
        dbContext.Users.Add(user);

        await dbContext.SaveChangesAsync();

        // ================================================================
        // مرحله ۵: ثبت موجودی اولیه (۱۰۰ واحد)
        // ================================================================
        // ⚠️ ثبت مستقیم StockMovement (نه از طریق Command):
        // این کار باعث می‌شود Setup تست مستقل از منطق Business باشد
        // و در صورت وجود باگ در Command، تست‌ها همچنان قابل‌اجرا باشند.
        // ================================================================

        var initialStock = StockMovement.Create(
            productId: product.Id,
            warehouseId: warehouse.Id,
            storageLocationId: null,
            movementType: MovementType.In,
            quantity: 100m,
            unitCost: product.CostPrice,
            referenceType: ReferenceType.Manual,
            referenceId: null,
            relatedMovementId: null,
            note: "موجودی اولیه تست");
        initialStock.TenantId = TestTenantId;

        dbContext.StockMovements.Add(initialStock);

        await dbContext.SaveChangesAsync();

        // ================================================================
        // مرحله ۶: ذخیره‌سازی شناسه‌ها برای استفاده در تست‌ها
        // ================================================================
        TestProductId = product.Id;
        TestWarehouseId = warehouse.Id;
        TestUserId = user.Id;
    }

    // ================================================================
    // پیاده‌سازی‌های Fake برای سرویس‌های زیرساختی
    // ================================================================

    /// <summary>
    /// پیاده‌سازی جعلی (Fake) از <see cref="ITenantProvider"/> برای تست‌ها.
    /// </summary>
    /// <remarks>
    /// این کلاس به‌جای خواندن TenantId از Context (مثل JWT یا HttpContext)،
    /// یک مقدار ثابت را که در زمان Setup مشخص شده است، بازمی‌گرداند.
    /// </remarks>
    private sealed class FakeTenantProvider(Guid tenantId) : ITenantProvider
    {
        public Guid GetCurrentTenantId() => tenantId;
    }

    /// <summary>
    /// پیاده‌سازی جعلی (Fake) از <see cref="ICurrentUserService"/> برای تست‌ها.
    /// </summary>
    /// <remarks>
    /// این کلاس به‌جای خواندن UserId از Context (مثل JWT یا HttpContext)،
    /// یک مقدار ثابت را که در زمان Setup مشخص شده است، بازمی‌گرداند.
    /// </remarks>
    private sealed class FakeCurrentUserService(Guid userId) : ICurrentUserService
    {
        public Guid? GetCurrentUserId() => userId;
    }
}