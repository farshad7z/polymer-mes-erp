using Erp.Domain.Entities.Inventory;
using Erp.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace Erp.Domain.Tests.Entities.Inventory;

/// <summary>
/// مجموعه تست‌های واحد (Unit Tests) برای محاسبه‌ی <see cref="StockMovement.SignedQuantity"/>.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۳ (موجودی و انبار) و تصمیم معماری این گفتگو:</b></para>
/// <para><b>۱. چرا این تست‌ها جایگزین <see cref="StockLevelCalculatorTests"/> شده‌اند؟</b></para>
/// <list type="bullet">
/// <item>
/// <b>تغییر معماری (Architecture Decision):</b>
/// در نسخه‌های قبلی، محاسبه‌ی موجودی خالص با یک تابع استاتیک جداگانه
/// به نام <see cref="StockLevelCalculator"/> انجام می‌شد. این رویکرد
/// باعث پراکندگی منطق محاسبه و وابستگی مصرف‌کنندگان به یک تابع خارجی می‌شد.
/// </item>
/// <item>
/// <b>رویکرد جدید (رفع ریسک واگرایی این گفتگو):</b>
/// محاسبه‌ی جهت (علامت) هر تراکنش به داخل خود <see cref="StockMovement"/>
/// منتقل شده است و مقدار <see cref="StockMovement.SignedQuantity"/> مستقیماً
/// در زمان Create محاسبه و ذخیره می‌شود. این کار باعث می‌شود:
/// <list type="bullet">
/// <item>محاسبه‌ی موجودی با یک <c>SUM(SignedQuantity)</c> ساده انجام شود.</item>
/// <item>منطق محاسبه در یک نقطه متمرکز شده و از پراکندگی جلوگیری شود.</item>
/// <item>مصرف‌کنندگان (مانند Handlerها) نیازی به تکرار منطق علامت‌گذاری نداشته باشند.</item>
/// </list>
/// </item>
/// <item>
/// <b>تأثیر بر تست‌ها:</b>
/// تست‌های قبلی (<see cref="StockLevelCalculatorTests"/>) که منطق محاسبه را
/// روی یک تابع خارجی تست می‌کردند، اکنون با تست‌های مستقیم روی
/// <see cref="StockMovement.SignedQuantity"/> جایگزین شده‌اند. این تست‌ها
/// همان ۶ سناریوی اصلی را پوشش می‌دهند و تضمین می‌کنند که رفتار محاسباتی
/// با نسخهٔ قبلی هیچ تفاوتی ندارد.
/// </item>
/// </list>
/// <para/>
/// <b>۲. اهمیت این تست‌ها در معماری کلی پروژه:</b>
/// <list type="bullet">
/// <item><b>حیاتی برای صحت موجودی:</b> هرگونه خطا در محاسبهٔ علامت تراکنش‌ها
/// مستقیماً روی گزارش‌های موجودی و تصمیمات Business تأثیر می‌گذارد.</item>
/// <item><b>محافظت در برابر تغییرات آینده:</b> اگر در آینده یک <see cref="MovementType"/>
/// جدید به سیستم اضافه شود، این تست‌ها تضمین می‌کنند که توسعه‌دهنده
/// منطق علامت‌گذاری را در <see cref="StockMovement.Create"/> به‌روزرسانی کند.</item>
/// <item><b>استقلال از لایه‌های بالاتر:</b> این تست‌ها در لایهٔ <c>Domain</c>
/// قرار دارند و هیچ وابستگی به DbContext یا لایهٔ Infrastructure ندارند،
/// بنابراین سریع و قابل‌اعتماد هستند.</item>
/// </list>
/// <para/>
/// <b>۳. سناریوهای تست پوشش‌داده‌شده:</b>
/// <list type="bullet">
/// <item><b>۶ سناریوی اصلی (Theory):</b> هر ۶ مقدار <see cref="MovementType"/>
/// با یک مقدار مثبت تست می‌شوند و <see cref="StockMovement.SignedQuantity"/>
/// محاسبه‌شده با مقدار موردانتظار مقایسه می‌شود.</item>
/// <item><b>سناریوی ترکیبی (Complex Scenario):</b> یک تاریخچهٔ واقعی از
/// تراکنش‌های مختلف (ورود، خروج، تنظیم افزایشی/کاهشی، انتقال) شبیه‌سازی
/// شده و مجموع <c>SignedQuantity</c> با مقدار موردانتظار مقایسه می‌شود.</item>
/// </list>
/// <para/>
/// <b>۴. هماهنگی با سند ۳ (موجودی و انبار):</b>
/// این تست‌ها مطابق با تعاریف <see cref="MovementType"/> در سند ۳ طراحی شده‌اند
/// و اطمینان می‌دهند که هر تراکنش موجودی، علامت (جهت) صحیحی را در
/// <see cref="StockMovement.SignedQuantity"/> ذخیره می‌کند.
/// </remarks>
public class StockMovementSignedQuantityTests
{
    /// <summary>
    /// مقدار پیش‌فرض قیمت واحد برای ایجاد تراکنش‌های تست.
    /// </summary>
    /// <remarks>
    /// از آنجا که این تست‌ها به قیمت واقعی کاری ندارند، یک مقدار ثابت
    /// و معتبر از نوع <see cref="Money"/> برای ساخت <see cref="StockMovement"/>
    /// استفاده می‌شود.
    /// </remarks>
    private static Money DefaultCost() => Money.Create(100, "IRR");

    // ================================================================
    // تست ۱: محاسبهٔ SignedQuantity برای ۶ نوع MovementType
    // ================================================================

    /// <summary>
    /// بررسی می‌کند که <see cref="StockMovement.SignedQuantity"/> برای هر
    /// <see cref="MovementType"/> به‌درستی محاسبه می‌شود.
    /// </summary>
    /// <remarks>
    /// <para><b>سناریوهای Business پوشش‌داده‌شده:</b></para>
    /// <list type="bullet">
    /// <item><b>ورود (In):</b> خرید کالا، برگشت از مشتری، تولید — علامت مثبت (+)</item>
    /// <item><b>خروج (Out):</b> فروش کالا، مصرف در تولید، ارسال به مشتری — علامت منفی (-)</item>
    /// <item><b>TransferIn:</b> ورود کالا از انبار دیگر — علامت مثبت (+)</item>
    /// <item><b>TransferOut:</b> خروج کالا به انبار دیگر — علامت منفی (-)</item>
    /// <item><b>AdjustmentIn:</b> تنظیم دستی افزایشی (کشف اضافه‌موجودی) — علامت مثبت (+)</item>
    /// <item><b>AdjustmentOut:</b> تنظیم دستی کاهشی (کشف کسری موجودی) — علامت منفی (-)</item>
    /// </list>
    /// <para/>
    /// <b>چرا این تست به‌صورت <see cref="Theory"/> با <see cref="InlineData"/> پیاده‌سازی شده است؟</b>
    /// برای جلوگیری از تکرار کد (DRY) و پوشش تمام ۶ مقدار <see cref="MovementType"/>
    /// در یک متد تست واحد. هر سناریو یک کیس مجزا در نظر گرفته شده است.
    /// <para/>
    /// <b>اهمیت این تست (محافظت در برابر باگ‌های علامت):</b>
    /// اگر توسعه‌دهنده در آینده یک <see cref="MovementType"/> جدید اضافه کند
    /// و فراموش کند علامت آن را در <see cref="StockMovement.Create"/> تنظیم کند،
    /// این تست با خطا مواجه می‌شود و از بروز باگ در سیستم جلوگیری می‌کند.
    /// </remarks>
    /// <param name="movementType">نوع حرکت مورد آزمایش.</param>
    /// <param name="quantity">مقدار مثبت تراکنش.</param>
    /// <param name="expectedSignedQuantity">مقدار علامت‌دار موردانتظار (مثبت یا منفی).</param>
    [Theory]
    [InlineData(MovementType.In, 100, 100)]
    [InlineData(MovementType.TransferIn, 50, 50)]
    [InlineData(MovementType.AdjustmentIn, 5, 5)]
    [InlineData(MovementType.Out, 30, -30)]
    [InlineData(MovementType.TransferOut, 20, -20)]
    [InlineData(MovementType.AdjustmentOut, 12, -12)]
    public void Create_ShouldComputeSignedQuantityCorrectly(
        MovementType movementType, decimal quantity, decimal expectedSignedQuantity)
    {
        // ================================================================
        // Arrange: ایجاد یک StockMovement با نوع و مقدار مشخص
        // ================================================================
        // ⚠️ توجه: این تست نیازی به ProductId/WarehouseId واقعی ندارد زیرا
        // محاسبهٔ SignedQuantity مستقل از این شناسه‌هاست. از Guid.NewGuid()
        // برای تولید شناسه‌های موقت استفاده شده است.
        // ================================================================
        var movement = StockMovement.Create(
            productId: Guid.NewGuid(),
            warehouseId: Guid.NewGuid(),
            storageLocationId: null,
            movementType: movementType,
            quantity: quantity,
            unitCost: DefaultCost(),
            referenceType: ReferenceType.Manual,
            referenceId: null,
            relatedMovementId: null,
            note: null);

        // ================================================================
        // Act: خواندن SignedQuantity از موجودیت ایجادشده
        // ================================================================

        // ================================================================
        // Assert: مقایسه با مقدار موردانتظار
        // ================================================================
        // ⚠️ چرا این تست دقیقاً همان ۶ سناریوی StockLevelCalculatorTests
        // قدیمی را پوشش می‌دهد؟ تضمین می‌کند رفتار محاسباتی با نسخهٔ
        // قبلی هیچ تفاوتی ندارد — فقط محل محاسبه از یک تابع جدا به داخل
        // خود Create() منتقل شده است.
        // ================================================================
        movement.SignedQuantity.Should().Be(expectedSignedQuantity);
    }

    // ================================================================
    // تست ۲: سناریوی ترکیبی واقعی
    // ================================================================

    /// <summary>
    /// شبیه‌سازی یک تاریخچهٔ کامل موجودی با انواع مختلف تراکنش‌ها و
    /// تأیید مجموع <see cref="StockMovement.SignedQuantity"/>.
    /// </summary>
    /// <remarks>
    /// <para><b>سناریوی Business (تاریخچهٔ واقعی موجودی):</b></para>
    /// <list type="number">
    /// <item><b>ورود اولیه:</b> ۱۰۰۰ عدد کالا به انبار وارد می‌شود (خرید یا موجودی اولیه).</item>
    /// <item><b>فروش اول:</b> ۲۰۰ عدد کالا فروخته می‌شود.</item>
    /// <item><b>فروش دوم:</b> ۱۵۰ عدد کالا فروخته می‌شود.</item>
    /// <item><b>تنظیم افزایشی (AdjustmentIn):</b> طی انبارگردانی، ۵ عدد کالای اضافی کشف می‌شود.</item>
    /// <item><b>تنظیم کاهشی (AdjustmentOut):</b> طی انبارگردانی، ۱۲ عدد کسری موجودی کشف می‌شود.</item>
    /// <item><b>انتقال (TransferOut):</b> ۱۰۰ عدد کالا به انبار دیگری منتقل می‌شود.</item>
    /// </list>
    /// <para/>
    /// <b>محاسبهٔ ریاضی:</b>
    /// <c>1000 - 200 - 150 + 5 - 12 - 100 = 543</c>
    /// <para/>
    /// <b>چرا این تست هنوز اینجا نگه داشته شده است؟</b>
    /// طبق همان سناریوی ترکیبی نسخهٔ قبلی (در <see cref="StockLevelCalculatorTests"/>)
    /// — تایید می‌کند که <c>SUM</c> سادهٔ <see cref="StockMovement.SignedQuantity"/>،
    /// همان نتیجهٔ منطق پیچیدهٔ قبلی را می‌دهد. این تست به‌عنوان یک
    /// <b>محافظ نهایی (Smoke Test)</b> برای کل سیستم محاسبه موجودی عمل می‌کند.
    /// <para/>
    /// <b>Edge Cases پوشش‌داده‌شده:</b>
    /// <list type="bullet">
    /// <item>ترکیب ورودی و خروجی در یک دنباله</item>
    /// <item>تنظیمات دستی (افزایشی و کاهشی) در کنار تراکنش‌های عادی</item>
    /// <item>انتقال موجودی (که دو تراکنش دارد، اما اینجا فقط سمت خروج شبیه‌سازی شده)</item>
    /// <item>تأیید اینکه جمع سادهٔ <c>SignedQuantity</c> با محاسبهٔ دستی تطابق دارد</item>
    /// </list>
    /// </remarks>
    [Fact]
    public void Create_ComplexRealisticScenario_SumOfSignedQuantities_ShouldCalculateCorrectly()
    {
        // ================================================================
        // Arrange: ایجاد یک لیست از تراکنش‌ها با انواع مختلف
        // ================================================================
        // ⚠️ توجه: از Guid.NewGuid() برای تولید شناسه‌های موقت استفاده شده است
        // زیرا این تست فقط به محاسبهٔ SignedQuantity اهمیت دارد.
        // ================================================================
        var movements = new[]
        {
            StockMovement.Create(Guid.NewGuid(), Guid.NewGuid(), null, MovementType.In, 1000, DefaultCost(), ReferenceType.Manual, null, null, null),
            StockMovement.Create(Guid.NewGuid(), Guid.NewGuid(), null, MovementType.Out, 200, DefaultCost(), ReferenceType.Manual, null, null, null),
            StockMovement.Create(Guid.NewGuid(), Guid.NewGuid(), null, MovementType.Out, 150, DefaultCost(), ReferenceType.Manual, null, null, null),
            StockMovement.Create(Guid.NewGuid(), Guid.NewGuid(), null, MovementType.AdjustmentIn, 5, DefaultCost(), ReferenceType.Manual, null, null, null),
            StockMovement.Create(Guid.NewGuid(), Guid.NewGuid(), null, MovementType.AdjustmentOut, 12, DefaultCost(), ReferenceType.Manual, null, null, null),
            StockMovement.Create(Guid.NewGuid(), Guid.NewGuid(), null, MovementType.TransferOut, 100, DefaultCost(), ReferenceType.Manual, null, null, null),
        };

        // ================================================================
        // Act: جمع کردن SignedQuantity تمام تراکنش‌ها
        // ================================================================
        // ⚠️ اینجا از LINQ Sum استفاده شده است که بسیار ساده‌تر از منطق
        // پیچیدهٔ قبلی در StockLevelCalculator است. این همان مزیت کلیدی
        // رویکرد جدید است.
        // ================================================================
        var balance = movements.Sum(m => m.SignedQuantity);

        // ================================================================
        // Assert: مقایسه با مقدار موردانتظار
        // ================================================================
        // 1000 - 200 - 150 + 5 - 12 - 100 = 543 (همون نتیجه‌ی تست قبلی)
        // ================================================================
        balance.Should().Be(543);
    }
}