using Erp.Application.Features.Inventory.Stock.GetStockLevel;
using Erp.Application.Features.Inventory.Stock.TransferStock;
using Erp.Domain.Entities.Inventory;
using Erp.IntegrationTests.Fixtures;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Erp.IntegrationTests.Inventory;

/// <summary>
/// مجموعه تست‌های یکپارچگی (Integration Tests) برای عملیات انتقال موجودی
/// (<see cref="TransferStockCommand"/>) — تمرکز بر روی Atomicity و صحت داده‌ها.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۵ (انتقال موجودی) و درخواست «Missing Tests» بررسی Grok:</b></para>
/// <para><b>۱. هدف این تست‌ها:</b></para>
/// <list type="bullet">
/// <item>تأیید این‌که عملیات انتقال موجودی به‌صورت <b>اتمیک (Atomic)</b> انجام می‌شود
/// (هر دو تراکنش TransferOut و TransferIn با هم موفق یا با هم شکست می‌خورند).</item>
/// <item>تأیید این‌که در صورت <b>کمبود موجودی</b> در انبار مبدأ، هیچ تغییری در هیچ‌یک از دو انبار اعمال نمی‌شود.</item>
/// <item>تأیید این‌که در صورت <b>موجودی کافی</b>، مقدار دقیق از مبدأ به مقصد منتقل می‌شود.</item>
/// </list>
/// <para/>
/// <b>۲. معماری تست (Test Architecture) — ایزوله‌سازی کامل (Isolation):</b>
/// <list type="bullet">
/// <item>هر تست یک <b>انبار مبدأ و مقصد کاملاً مستقل</b> برای خود ایجاد می‌کند
/// تا از تداخل داده‌ها بین تست‌ها جلوگیری شود (طبق اصلاح این گفتگو).</item>
/// <item>استفاده از <see cref="IClassFixture{T}"/> برای به‌اشتراک‌گذاری منابع مشترک
/// (مانند TenantId و ProductId) بین تست‌ها، اما نه داده‌های قابل‌تغییر.</item>
/// <item>ثبت مستقیم <see cref="StockMovement"/> برای تنظیم موجودی اولیه (نه از طریق
/// <see cref="AdjustStockCommand"/>) تا وابستگی به منطق تست‌شده را حذف کند
/// (طبق اصل «Setup تست نباید به منطق مورد تست وابسته باشد»).</item>
/// </list>
/// <para/>
/// <b>۳. اصلاحات مهم این گفتگو (رفع یافته‌های کشف‌شده در بررسی مشترک کاربر + Grok):</b>
/// <list type="bullet">
/// <item>
/// <b>مشکل قبلی:</b> نسخهٔ قبلی این کلاس از <c>fixture.TestWarehouseId</c> مشترک
/// به‌عنوان انبار مبدأ استفاده می‌کرد. چون <see cref="IClassFixture{T}"/> یک Instance
/// مشترک بین تمام تست‌های کلاس است و xUnit هیچ تضمینی برای ترتیب اجرای تست‌ها نمی‌دهد،
/// تست <c>WithSufficientStock</c> (که واقعاً ۳۰ واحد را Commit می‌کند، نه فقط شبیه‌سازی)
/// می‌توانست موجودی مشترک را قبل از اجرای تست دیگر تغییر دهد و باعث شکست غیرقابل‌پیش‌بینی
/// (بسته به ترتیب اجرا) شود.
/// </item>
/// <item>
/// <b>راه‌حل:</b> دقیقاً همان الگویی که قبلاً فقط برای انبار <b>مقصد</b> رعایت شده بود
/// (ساخت مستقل به‌ازای هر تست)، حالا برای انبار <b>مبدأ</b> هم اعمال شده است — هر تست
/// هم مبدأ و هم مقصد را از صفر و مستقل از فیکسچر مشترک می‌سازد، با موجودی اولیهٔ اختصاصی خودش.
/// </item>
/// </list>
/// </remarks>
public sealed class StockTransferAtomicityTests(InventoryTestFixture fixture) : IClassFixture<InventoryTestFixture>
{
    // ================================================================
    // تست ۱: عدم‌کفایت موجودی (Insufficient Stock)
    // ================================================================

    /// <summary>
    /// سناریو: تلاش برای انتقال مقدار بیشتر از موجودی موجود در انبار مبدأ.
    /// </summary>
    /// <remarks>
    /// <para><b>سناریوی Business:</b></para>
    /// انبار مبدأ دارای ۱۰۰ واحد موجودی است، اما کاربر درخواست انتقال ۵۰۰ واحد را می‌دهد.
    /// سیستم باید عملیات را <b>رد</b> کند و هیچ تغییری در هیچ‌یک از دو انبار ایجاد نشود.
    /// <para/>
    /// <b>مراحل اجرا:</b>
    /// <list type="number">
    /// <item>ایجاد یک انبار مبدأ با ۱۰۰ واحد موجودی (با ثبت مستقیم StockMovement).</item>
    /// <item>ایجاد یک انبار مقصد خالی (بدون موجودی).</item>
    /// <item>ارسال <see cref="TransferStockCommand"/> با مقدار ۵۰۰ (بیش از موجودی).</item>
    /// <item>بررسی شکست عملیات و پیام خطای مناسب.</item>
    /// <item>بررسی این‌که موجودی هر دو انبار بدون تغییر باقی مانده است.</item>
    /// </list>
    /// <para/>
    /// <b>موارد تأیید (Assertions):</b>
    /// <list type="bullet">
    /// <item><c>result.IsSuccess</c> باید <c>false</c> باشد.</item>
    /// <item><c>result.ErrorMessage</c> باید شامل عبارت «کافی نیست» باشد.</item>
    /// <item>موجودی مبدأ باید برابر با مقدار اولیه (۱۰۰) باقی بماند.</item>
    /// <item>موجودی مقصد باید صفر باقی بماند.</item>
    /// </list>
    /// <para/>
    /// <b>چرا مبدأ مستقل ساخته می‌شود (نه <c>fixture.TestWarehouseId</c>):</b>
    /// طبق اصلاح این گفتگو، این تست باید کاملاً مستقل از سایر تست‌های همین کلاس
    /// و از <c>fixture.TestProductId</c> مشترک (که تست‌های دیگری هم ممکن است رویش
    /// کار کنند) ایزوله باشد. استفاده از داده‌های مشترک قابل‌تغییر باعث
    /// شکست‌های غیرقابل‌پیش‌بینی و وابسته به ترتیب اجرا می‌شود.
    /// </remarks>
    [Fact]
    public async Task TransferStock_WithInsufficientSourceStock_ShouldFailAndNotModifyEitherWarehouse()
    {
        // ================================================================
        // Arrange: ایجاد Scope و دریافت ISender
        // ================================================================
        using var scope = fixture.ServiceProvider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        // ================================================================
        // ایجاد داده‌های تست مستقل (ایزوله)
        // ================================================================
        // ⚠️ توجه: هم مبدأ و هم مقصد به‌طور کامل مستقل از فیکسچر مشترک
        // ساخته می‌شوند تا هیچ تداخلی بین تست‌ها وجود نداشته باشد.
        // ================================================================
        var (sourceWarehouseId, initialSourceStock) = await CreateWarehouseWithStockAsync(scope, quantity: 100);
        var destinationWarehouseId = await CreateEmptyWarehouseAsync(scope);

        // ================================================================
        // Act: ارسال درخواست انتقال با مقدار بیشتر از موجودی
        // ================================================================
        var command = new TransferStockCommand(
            fixture.TestProductId,
            sourceWarehouseId,
            destinationWarehouseId,
            Quantity: 500,
            Note: "تست عدم‌کفایت موجودی");

        var result = await sender.Send(command);

        // ================================================================
        // Assert: بررسی شکست عملیات و عدم تغییر موجودی‌ها
        // ================================================================

        // ۱. عملیات باید ناموفق باشد
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("کافی نیست");

        // ۲. موجودی مبدأ باید بدون تغییر باقی بماند
        var sourceStockResult = await sender.Send(
            new GetStockLevelQuery(fixture.TestProductId, sourceWarehouseId));
        sourceStockResult.Value.Should().Be(
            initialSourceStock,
            "موجودی مبدأ نباید دست‌نخورده تغییر کند");

        // ۳. موجودی مقصد باید صفر باقی بماند (هیچ ورودی ثبت نشود)
        var destinationStockResult = await sender.Send(
            new GetStockLevelQuery(fixture.TestProductId, destinationWarehouseId));
        destinationStockResult.Value.Should().Be(
            0,
            "موجودی مقصد نباید حتی جزئی افزایش پیدا کند");
    }

    // ================================================================
    // تست ۲: موجودی کافی (Sufficient Stock)
    // ================================================================

    /// <summary>
    /// سناریو: انتقال موفق موجودی با مقدار کافی در انبار مبدأ.
    /// </summary>
    /// <remarks>
    /// <para><b>سناریوی Business:</b></para>
    /// انبار مبدأ دارای ۱۰۰ واحد موجودی است و کاربر درخواست انتقال ۳۰ واحد را می‌دهد.
    /// سیستم باید عملیات را با موفقیت انجام دهد و موجودی را به‌طور دقیق از مبدأ به مقصد منتقل کند.
    /// <para/>
    /// <b>مراحل اجرا:</b>
    /// <list type="number">
    /// <item>ایجاد یک انبار مبدأ با ۱۰۰ واحد موجودی (با ثبت مستقیم StockMovement).</item>
    /// <item>ایجاد یک انبار مقصد خالی (بدون موجودی).</item>
    /// <item>ارسال <see cref="TransferStockCommand"/> با مقدار ۳۰ (کمتر از موجودی).</item>
    /// <item>بررسی موفقیت عملیات.</item>
    /// <item>بررسی این‌که موجودی مبدأ ۳۰ واحد کاهش و موجودی مقصد ۳۰ واحد افزایش یافته است.</item>
    /// </list>
    /// <para/>
    /// <b>موارد تأیید (Assertions):</b>
    /// <list type="bullet">
    /// <item><c>result.IsSuccess</c> باید <c>true</c> باشد.</item>
    /// <item>موجودی مبدأ باید برابر با <c>initialSourceStock - 30</c> باشد.</item>
    /// <item>موجودی مقصد باید برابر با ۳۰ باشد.</item>
    /// </list>
    /// <para/>
    /// <b>چرا مقایسه با <c>initialSourceStock - 30</c> (نه عدد ثابت ۷۰):</b>
    /// طبق همان اصل استقلال — اگرچه در این نسخه <c>initialSourceStock</c> همیشه ۱۰۰
    /// است (چون خودمان اینجا آن را ست کردیم)، نوشتن این‌طور محاسبه‌شده تضمین می‌کند
    /// اگر روزی مقدار اولیه در <see cref="CreateWarehouseWithStockAsync"/> تغییر کرد،
    /// این Assertion خودکار هماهنگ بماند، نه یک عدد Hardcode که ممکن است فراموش شود به‌روز شود.
    /// <para/>
    /// <b>چرا این تست هم مبدأ و مقصد کاملاً مستقل خودش را می‌سازد (نه به‌اشتراک‌گذاری با تست بالا):</b>
    /// این دقیقاً همان اصلاح ریشه‌ای این گفتگو است — هیچ دو تستی نباید یک رکورد
    /// انبار قابل‌تغییر را به‌اشتراک بگذارند. این کار از تداخل داده‌ها و شکست‌های
    /// وابسته به ترتیب اجرا جلوگیری می‌کند.
    /// </remarks>
    [Fact]
    public async Task TransferStock_WithSufficientStock_ShouldMoveExactQuantityBetweenWarehouses()
    {
        // ================================================================
        // Arrange: ایجاد Scope و دریافت ISender
        // ================================================================
        using var scope = fixture.ServiceProvider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        // ================================================================
        // ایجاد داده‌های تست مستقل (ایزوله)
        // ================================================================
        var (sourceWarehouseId, initialSourceStock) = await CreateWarehouseWithStockAsync(scope, quantity: 100);
        var destinationWarehouseId = await CreateEmptyWarehouseAsync(scope);

        // ================================================================
        // Act: ارسال درخواست انتقال با مقدار معتبر
        // ================================================================
        var command = new TransferStockCommand(
            fixture.TestProductId,
            sourceWarehouseId,
            destinationWarehouseId,
            Quantity: 30,
            Note: "تست انتقال موفق");

        var result = await sender.Send(command);

        // ================================================================
        // Assert: بررسی موفقیت و صحت انتقال موجودی
        // ================================================================

        // ۱. عملیات باید موفق باشد
        result.IsSuccess.Should().BeTrue();

        // ۲. موجودی مبدأ باید دقیقاً ۳۰ واحد کاهش یابد
        var sourceStockResult = await sender.Send(
            new GetStockLevelQuery(fixture.TestProductId, sourceWarehouseId));
        sourceStockResult.Value.Should().Be(
            initialSourceStock - 30,
            "موجودی مبدأ باید دقیقاً به اندازهٔ مقدار انتقال کاهش یابد");

        // ۳. موجودی مقصد باید دقیقاً ۳۰ واحد افزایش یابد
        var destinationStockResult = await sender.Send(
            new GetStockLevelQuery(fixture.TestProductId, destinationWarehouseId));
        destinationStockResult.Value.Should().Be(
            30,
            "موجودی مقصد باید دقیقاً به اندازهٔ مقدار انتقال افزایش یابد");
    }

    // ================================================================
    // متدهای کمکی (Helper Methods) برای Setup تست‌ها
    // ================================================================

    /// <summary>
    /// ایجاد یک انبار جدید با موجودی اولیهٔ مشخص (ثبت مستقیم StockMovement).
    /// </summary>
    /// <param name="scope">Scope برای دریافت DbContext.</param>
    /// <param name="quantity">مقدار موجودی اولیه (برای انبار مبدأ).</param>
    /// <returns>
    /// یک Tuple شامل شناسهٔ انبار و مقدار موجودی اولیه.
    /// </returns>
    /// <remarks>
    /// <para><b>چرا ثبت مستقیم <see cref="StockMovement"/> (نه فراخوانی <see cref="AdjustStockCommand"/>):</b></para>
    /// طبق همان اصل «Setup تست نباید به منطقی که قرار است تست شود وابسته باشد»
    /// که در <see cref="InventoryTestFixture.SeedTestDataAsync"/> هم رعایت شده —
    /// اگر <c>AdjustStockCommand</c> در آینده باگ‌دار شود، نباید این تست‌های
    /// Transfer را هم به‌اشتباه شکست بدهد.
    /// <para/>
    /// <b>جزئیات پیاده‌سازی:</b>
    /// <list type="number">
    /// <item>ایجاد یک انبار جدید با نام و کد یکتا (با Guid تصادفی).</item>
    /// <item>تنظیم <c>TenantId</c> به مقدار <c>fixture.TestTenantId</c> (با استفاده از <see cref="IgnoreQueryFilters"/>).</item>
    /// <item>ثبت یک <see cref="StockMovement"/> از نوع <see cref="MovementType.In"/> با مقدار درخواستی.</item>
    /// <item>ذخیره‌سازی در دیتابیس و بازگرداندن شناسهٔ انبار و مقدار اولیه.</item>
    /// </list>
    /// <para/>
    /// <b>نکتهٔ Multi-Tenancy:</b>
    /// از <see cref="IgnoreQueryFilters"/> برای دسترسی به <c>TenantId</c> استفاده شده است
    /// زیرا این عملیات در لایهٔ Infrastructure (و نه Application) انجام می‌شود و
    /// نیاز به تنظیم دستی Tenant دارد.
    /// </remarks>
    private async Task<(Guid WarehouseId, decimal InitialQuantity)> CreateWarehouseWithStockAsync(
        IServiceScope scope, decimal quantity)
    {
        // دریافت DbContext از Scope
        var dbContext = scope.ServiceProvider.GetRequiredService<Erp.Infrastructure.Persistence.ErpDbContext>();

        // ================================================================
        // مرحله ۱: ایجاد انبار جدید با نام و کد یکتا
        // ================================================================
        var warehouse = Warehouse.Create(
            name: $"انبار تست مبدأ {Guid.NewGuid():N}",
            code: $"WH-SRC-{Guid.NewGuid():N}"[..15], // حداکثر ۱۵ کاراکتر برای کد
            address: null);

        // تنظیم TenantId برای انبار (چون در این Scope Tenant جاری وجود ندارد)
        warehouse.TenantId = fixture.TestTenantId;
        dbContext.Warehouses.Add(warehouse);
        await dbContext.SaveChangesAsync();

        // ================================================================
        // مرحله ۲: دریافت اطلاعات کالا (برای UnitCost)
        // ================================================================
        // ⚠️ استفاده از IgnoreQueryFilters برای دسترسی به کالا در Tenant مشخص
        // ================================================================
        var product = await dbContext.Products
            .IgnoreQueryFilters()
            .FirstAsync(p => p.Id == fixture.TestProductId);

        // ================================================================
        // مرحله ۳: ثبت موجودی اولیه با یک StockMovement مستقیم
        // ================================================================
        var initialStock = StockMovement.Create(
            productId: fixture.TestProductId,
            warehouseId: warehouse.Id,
            storageLocationId: null,
            movementType: MovementType.In,
            quantity: quantity,
            unitCost: product.CostPrice,
            referenceType: ReferenceType.Manual,
            referenceId: null,
            relatedMovementId: null,
            note: "موجودی اولیه تست Transfer");

        // تنظیم TenantId برای StockMovement
        initialStock.TenantId = fixture.TestTenantId;

        dbContext.StockMovements.Add(initialStock);
        await dbContext.SaveChangesAsync();

        // ================================================================
        // بازگرداندن شناسهٔ انبار و مقدار اولیه
        // ================================================================
        return (warehouse.Id, quantity);
    }

    /// <summary>
    /// ایجاد یک انبار کاملاً خالی (بدون موجودی) برای استفاده به‌عنوان مقصد.
    /// </summary>
    /// <param name="scope">Scope برای دریافت DbContext.</param>
    /// <returns>شناسهٔ انبار جدید ایجادشده.</returns>
    /// <remarks>
    /// <para><b>سناریو:</b></para>
    /// هر تست نیاز به یک انبار مقصد خالی دارد تا موجودی دقیقاً از صفر شروع شود
    /// و بتوان افزایش موجودی را به‌درستی اندازه‌گیری کرد.
    /// <para/>
    /// <b>جزئیات پیاده‌سازی:</b>
    /// <list type="number">
    /// <item>ایجاد یک انبار جدید با نام و کد یکتا (با Guid تصادفی).</item>
    /// <item>تنظیم <c>TenantId</c> به مقدار <c>fixture.TestTenantId</c>.</item>
    /// <item>ذخیره‌سازی در دیتابیس و بازگرداندن شناسه.</item>
    /// </list>
    /// <para/>
    /// <b>نکتهٔ ایزوله‌سازی:</b>
    /// هر تست انبار مقصد خودش را می‌سازد، بنابراین هیچ داده‌ای بین تست‌ها به‌اشتراک گذاشته نمی‌شود.
    /// </remarks>
    private async Task<Guid> CreateEmptyWarehouseAsync(IServiceScope scope)
    {
        // دریافت DbContext از Scope
        var dbContext = scope.ServiceProvider.GetRequiredService<Erp.Infrastructure.Persistence.ErpDbContext>();

        // ================================================================
        // ایجاد انبار جدید با نام و کد یکتا
        // ================================================================
        var warehouse = Warehouse.Create(
            name: $"انبار تست مقصد {Guid.NewGuid():N}",
            code: $"WH-DST-{Guid.NewGuid():N}"[..15], // حداکثر ۱۵ کاراکتر برای کد
            address: null);

        // تنظیم TenantId برای انبار
        warehouse.TenantId = fixture.TestTenantId;

        dbContext.Warehouses.Add(warehouse);
        await dbContext.SaveChangesAsync();

        // ================================================================
        // بازگرداندن شناسهٔ انبار جدید
        // ================================================================
        return warehouse.Id;
    }
}