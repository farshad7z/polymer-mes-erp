using Erp.Application.Common.Interfaces;
using Erp.Application.Features.Inventory.Stock.AdjustStock;
using Erp.IntegrationTests.Fixtures;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Erp.IntegrationTests.Inventory;

/// <summary>
/// مجموعه‌ی تست‌های یکپارچگی (Integration Tests) برای بررسی دسترسی سطح منبع (Resource Access)
/// در عملیات‌های موجودی — طبق سند ۲، بخش ۷.۴ و ۷.۵، و سند ۳، بخش ۷.۵.
/// </summary>
/// <remarks>
/// <para><b>مطابق با درخواست Grok برای «Missing Tests»:</b></para>
/// این کلاس تست‌های مربوط به <see cref="IResourceAccessChecker"/> و نحوهٔ اعمال
/// دسترسی‌های سطح منبع (Warehouse Access) در عملیات‌های موجودی را پوشش می‌دهد.
/// <para/>
/// <b>سناریوی اصلی (طبق سند ۳، بخش ۷.۵ و سند ۲، بخش ۷.۶):</b>
/// «سارا» یک کاربر است که به انبار خاصی دسترسی ندارد یا فقط دسترسی خواندنی دارد.
/// این تست‌ها تأیید می‌کنند که سیستم به‌درستی از انجام عملیات نوشتن (مانند AdjustStock)
/// توسط چنین کاربرانی جلوگیری می‌کند.
/// <para/>
/// <b>سطوح دسترسی بررسی‌شده:</b>
/// <list type="bullet">
/// <item><b>بدون دسترسی:</b> کاربر هیچ رکورد <see cref="UserWarehouseAccess"/> برای انبار هدف ندارد
/// و <c>HasAccessToAllWarehouses = false</c> است.</item>
/// <item><b>دسترسی فقط خواندنی (ReadOnly):</b> کاربر دارای <see cref="AccessLevel.ReadOnly"/>
/// برای انبار هدف است و نباید بتواند عملیات نوشتن انجام دهد.</item>
/// </list>
/// <para/>
/// <b>چرا تست‌های یکپارچگی به‌جای تست‌های واحد؟</b>
/// منطق <see cref="IResourceAccessChecker"/> به‌طور مستقیم به <see cref="DbContext"/>
/// و کوئری‌های دیتابیس روی جداول <see cref="User"/> و <see cref="UserWarehouseAccess"/>
/// وابسته است. تست‌های واحد با Mock نمی‌توانند پیچیدگی‌های شرطی (مانند ترکیب
/// <c>HasAccessToAllWarehouses</c> و رکوردهای <c>UserWarehouseAccess</c>) را
/// به‌درستی شبیه‌سازی کنند.
/// </remarks>
public sealed class StockResourceAccessTests(InventoryTestFixture fixture) : IClassFixture<InventoryTestFixture>
{
    /// <summary>
    /// سناریو: کاربر بدون هیچ دسترسی به انبار، تلاش برای تنظیم دستی موجودی (AdjustStock).
    /// </summary>
    /// <remarks>
    /// <para><b>سناریوی تست (طبق سند ۲، بخش ۷.۶):</b></para>
    /// <list type="number">
    /// <item>یک کاربر با <c>HasAccessToAllWarehouses = false</c> ایجاد می‌شود.</item>
    /// <item>هیچ رکورد <see cref="UserWarehouseAccess"/> برای این کاربر و انبار هدف ثبت نمی‌شود.</item>
    /// <item>کاربر سعی می‌کند عملیات <see cref="AdjustStockCommand"/> را روی انبار هدف انجام دهد.</item>
    /// <item>عملیات باید با خطای «دسترسی ندارید» رد شود.</item>
    /// </list>
    /// <para/>
    /// <b>تأییدیه‌ها (Assertions):</b>
    /// <list type="bullet">
    /// <item>نتیجه‌ی عملیات ناموفق است (<c>IsSuccess = false</c>).</item>
    /// <item>پیام خطا شامل عبارت «دسترسی ندارید» است.</item>
    /// </list>
    /// <para/>
    /// <b>چرا یک DI Container جداگانه (نه استفاده از fixture.ServiceProvider مستقیم)؟</b>
    /// طبق طراحی <see cref="InventoryTestFixture"/>، سرویس‌های <see cref="ITenantProvider"/>
    /// و <see cref="ICurrentUserService"/> با یک UserId ثابت (که <c>HasAccessToAllWarehouses = true</c> دارد)
    /// ثبت شده‌اند. این تست باید یک کاربر <b>متفاوت</b> و <b>محدود</b> را شبیه‌سازی کند —
    /// پس یک DI Container مستقل با یک <see cref="FixedCurrentUserService"/> متفاوت لازم است.
    /// <para/>
    /// <b>نکتهٔ کلیدی این تست:</b>
    /// این کاربر محدود، هیچ رکورد <see cref="UserWarehouseAccess"/> برای <c>TestWarehouseId</c> ندارد
    /// و <c>HasAccessToAllWarehouses</c> هم <c>false</c> است — دقیقاً سناریوی «سارا» از سند ۳.
    /// </remarks>
    [Fact]
    public async Task AdjustStock_UserWithoutWarehouseAccess_ShouldBeRejected()
    {
        // ================================================================
        // مرحله ۱: آماده‌سازی (Arrange) — ایجاد یک کاربر محدود با DI Container جداگانه
        // ================================================================
        var services = new ServiceCollection();
        var restrictedUserId = Guid.NewGuid();

        // پیکربندی سرویس‌ها با یک کاربر محدود (HasAccessToAllWarehouses = false)
        ConfigureServicesForRestrictedUser(services, restrictedUserId);
        await using var restrictedProvider = services.BuildServiceProvider();

        // ================================================================
        // مرحله ۲: اجرا (Act)
        // ================================================================
        using var scope = restrictedProvider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var command = new AdjustStockCommand(
            fixture.TestProductId,
            fixture.TestWarehouseId,
            StorageLocationId: null,
            Quantity: 10,
            IsIncrease: true,
            Note: "تلاش بدون دسترسی");

        var result = await sender.Send(command);

        // ================================================================
        // مرحله ۳: تأیید (Assert)
        // ================================================================
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("دسترسی ندارید");
    }

    /// <summary>
    /// سناریو: کاربر با دسترسی فقط خواندنی (ReadOnly) به انبار، تلاش برای تنظیم دستی موجودی (AdjustStock).
    /// </summary>
    /// <remarks>
    /// <para><b>سناریوی تست (طبق سند ۲، بخش ۷.۴):</b></para>
    /// <list type="number">
    /// <item>یک کاربر با <c>HasAccessToAllWarehouses = false</c> ایجاد می‌شود.</item>
    /// <item>یک رکورد <see cref="UserWarehouseAccess"/> با <see cref="AccessLevel.ReadOnly"/>
    /// برای این کاربر و انبار هدف ثبت می‌شود.</item>
    /// <item>کاربر سعی می‌کند عملیات <see cref="AdjustStockCommand"/> (نوشتن) را روی انبار هدف انجام دهد.</item>
    /// <item>عملیات باید با خطای «دسترسی ندارید» رد شود.</item>
    /// </list>
    /// <para/>
    /// <b>تأییدیه‌ها (Assertions):</b>
    /// <list type="bullet">
    /// <item>نتیجه‌ی عملیات ناموفق است (<c>IsSuccess = false</c>).</item>
    /// <item>پیام خطا شامل عبارت «دسترسی ندارید» است.</item>
    /// </list>
    /// <para/>
    /// <b>چرا این تست جدا از تست بالا مهم است؟</b>
    /// سند ۲ (بخش ۷.۴) صریح دو سطح دسترسی (<see cref="AccessLevel.ReadOnly"/> و
    /// <see cref="AccessLevel.ReadWrite"/>) تعریف کرده است — این تست تأیید می‌کند که
    /// «هیچ دسترسی» و «فقط دسترسی خواندن» هر دو به‌درستی از نوشتن جلوگیری می‌کنند،
    /// نه فقط حالت اول.
    /// <para/>
    /// <b>نکتهٔ فنی (تنظیم Id کاربر با Reflection):</b>
    /// از آنجا که <see cref="User.Create"/> یک شناسهٔ جدید (Guid) تولید می‌کند،
    /// برای اینکه شناسهٔ کاربر با <c>restrictedUserId</c> (که در <see cref="FixedCurrentUserService"/>
    /// استفاده شده است) مطابقت داشته باشد، از <see cref="Reflection"/> برای تنظیم
    /// مقدار <c>Id</c> استفاده می‌شود. این کار تضمین می‌کند که <see cref="IResourceAccessChecker"/>
    /// بتواند کاربر را در دیتابیس پیدا کند.
    /// </remarks>
    [Fact]
    public async Task AdjustStock_UserWithReadOnlyWarehouseAccess_ShouldBeRejectedForWrite()
    {
        // ================================================================
        // مرحله ۱: آماده‌سازی (Arrange) — ایجاد کاربر با دسترسی فقط خواندنی
        // ================================================================
        var services = new ServiceCollection();
        var readOnlyUserId = Guid.NewGuid();

        // پیکربندی سرویس‌ها با یک کاربر محدود (HasAccessToAllWarehouses = false)
        ConfigureServicesForRestrictedUser(services, readOnlyUserId);
        await using var readOnlyProvider = services.BuildServiceProvider();

        // ================================================================
        // مرحله ۱-ب: ایجاد کاربر و رکورد UserWarehouseAccess با دسترسی ReadOnly
        // ================================================================
        using (var setupScope = readOnlyProvider.CreateScope())
        {
            var dbContext = setupScope.ServiceProvider.GetRequiredService<Erp.Infrastructure.Persistence.ErpDbContext>();

            // ایجاد کاربر
            var user = Erp.Domain.Entities.Core.User.Create(
                username: "readonly.user",
                passwordHash: "irrelevant-hash",
                firstName: "ReadOnly",
                lastName: "User");

            user.TenantId = fixture.TestTenantId;

            // ================================================================
            // تنظیم Id کاربر با Reflection
            // ================================================================
            // ⚠️ چرا Id این کاربر باید دقیقاً readOnlyUserId باشد:
            // چون FakeCurrentUserService با همین شناسه ثبت شده است و
            // IResourceAccessChecker باید دقیقاً همین رکورد User را در دیتابیس پیدا کند.
            // ================================================================
            typeof(Erp.Domain.Common.AuditableEntity)
                .GetProperty(nameof(Erp.Domain.Common.AuditableEntity.Id))!
                .SetValue(user, readOnlyUserId);

            dbContext.Users.Add(user);

            // ایجاد رکورد UserWarehouseAccess با سطح ReadOnly
            var access = Erp.Domain.Entities.Inventory.UserWarehouseAccess.Create(
                userId: readOnlyUserId,
                warehouseId: fixture.TestWarehouseId,
                accessLevel: Erp.Domain.Entities.Inventory.AccessLevel.ReadOnly,
                grantedByUserId: fixture.TestUserId);

            dbContext.UserWarehouseAccesses.Add(access);

            await dbContext.SaveChangesAsync();
        }

        // ================================================================
        // مرحله ۲: اجرا (Act)
        // ================================================================
        using var scope = readOnlyProvider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var command = new AdjustStockCommand(
            fixture.TestProductId,
            fixture.TestWarehouseId,
            StorageLocationId: null,
            Quantity: 10,
            IsIncrease: true,
            Note: "تلاش نوشتن با دسترسی فقط‌خواندنی");

        var result = await sender.Send(command);

        // ================================================================
        // مرحله ۳: تأیید (Assert)
        // ================================================================
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("دسترسی ندارید");
    }

    /// <summary>
    /// پیکربندی سرویس‌های DI برای یک کاربر محدود (بدون دسترسی کامل به انبارها).
    /// </summary>
    /// <param name="services">مجموعه‌ی سرویس‌های DI که باید پیکربندی شوند.</param>
    /// <param name="userId">شناسهٔ کاربر محدود که در <see cref="ICurrentUserService"/> استفاده می‌شود.</param>
    /// <remarks>
    /// <para><b>چرا این متد کمکی جداگانه تعریف شده است؟</b></para>
    /// <list type="bullet">
    /// <item>برای جلوگیری از تکرار کد پیکربندی DI در هر تست (اصل DRY).</item>
    /// <item>برای اطمینان از یکپارچگی پیکربندی بین تست‌های مختلف.</item>
    /// <item>برای سهولت در تغییر یا افزودن سرویس‌های جدید در آینده.</item>
    /// </list>
    /// <para/>
    /// <b>سرویس‌های پیکربندی‌شده:</b>
    /// <list type="bullet">
    /// <item><see cref="ErpDbContext"/> — با استفاده از رشته‌ی اتصال فیکسچر.</item>
    /// <item><see cref="IApplicationDbContext"/> و <see cref="IUnitOfWork"/> — ثبت به‌عنوان Scoped.</item>
    /// <item><see cref="AuditableEntitySaveChangesInterceptor"/> — برای مدیریت خودکار AuditableEntity.</item>
    /// <item><see cref="ITenantProvider"/> — با یک Tenant ثابت (از فیکسچر).</item>
    /// <item><see cref="ICurrentUserService"/> — با شناسهٔ کاربر محدود.</item>
    /// <item><see cref="IResourceAccessChecker"/> — با پیاده‌سازی واقعی <see cref="ResourceAccessChecker"/>.</item>
    /// <item><see cref="IMediator"/> — با ثبت تمام Handlers از اسمبلی <c>Erp.Application</c>
    /// و افزودن <see cref="TransactionBehavior{TRequest,TResponse}"/> به عنوان Pipeline Behavior.</item>
    /// </list>
    /// <para/>
    /// <b>نکتهٔ معماری مهم:</b>
    /// این پیکربندی از <b>بدون Mock</b> استفاده می‌کند و تمام سرویس‌های واقعی را
    /// با یک دیتابیس واقعی (از فیکسچر) اجرا می‌کند. این کار باعث می‌شود تست‌ها
    /// رفتار واقعی سیستم را به‌طور کامل تأیید کنند.
    /// </remarks>
    private void ConfigureServicesForRestrictedUser(IServiceCollection services, Guid userId)
    {
        // ثبت DbContext با رشته‌ی اتصال از فیکسچر
        services.AddDbContext<Erp.Infrastructure.Persistence.ErpDbContext>(options =>
            options.UseNpgsql(fixture.ConnectionString));

        // ثبت اینترفیس‌های DbContext
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<Erp.Infrastructure.Persistence.ErpDbContext>());
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<Erp.Infrastructure.Persistence.ErpDbContext>());

        // ثبت Interceptor برای AuditableEntity
        services.AddScoped<Erp.Infrastructure.Persistence.Interceptors.AuditableEntitySaveChangesInterceptor>();

        // ثبت TenantProvider و CurrentUserService با مقادیر ثابت (برای این تست)
        services.AddScoped<ITenantProvider>(_ => new FixedTenantProvider(fixture.TestTenantId));
        services.AddScoped<ICurrentUserService>(_ => new FixedCurrentUserService(userId));

        // ثبت ResourceAccessChecker با پیاده‌سازی واقعی
        services.AddScoped<IResourceAccessChecker, Erp.Infrastructure.Services.ResourceAccessChecker>();

        // ثبت MediatR با تمام Handlers و Behaviors
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(Erp.Application.ApplicationAssemblyMarker).Assembly);
            cfg.AddOpenBehavior(typeof(Erp.Application.Common.Behaviors.TransactionBehavior<,>));
        });
    }

    /// <summary>
    /// پیاده‌سازی ثابت (Fake) از <see cref="ITenantProvider"/> برای تست‌ها.
    /// </summary>
    /// <remarks>
    /// این کلاس یک Tenant ثابت را از طریق سازنده دریافت کرده و در هر بار فراخوانی
    /// <see cref="GetCurrentTenantId"/> همان مقدار را بازمی‌گرداند.
    /// </remarks>
    private sealed class FixedTenantProvider(Guid tenantId) : ITenantProvider
    {
        public Guid GetCurrentTenantId() => tenantId;
    }

    /// <summary>
    /// پیاده‌سازی ثابت (Fake) از <see cref="ICurrentUserService"/> برای تست‌ها.
    /// </summary>
    /// <remarks>
    /// این کلاس یک شناسهٔ کاربر ثابت را از طریق سازنده دریافت کرده و در هر بار فراخوانی
    /// <see cref="GetCurrentUserId"/> همان مقدار را بازمی‌گرداند.
    /// </remarks>
    private sealed class FixedCurrentUserService(Guid userId) : ICurrentUserService
    {
        public Guid? GetCurrentUserId() => userId;
    }
}