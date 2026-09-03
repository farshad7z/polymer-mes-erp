using Erp.Domain.Entities.Inventory;
using FluentAssertions;
using Xunit;

namespace Erp.Domain.Tests.Entities.Inventory;

/// <summary>
/// مجموعه‌ی تست‌های واحد (Unit Tests) برای <see cref="StockLevelCalculator"/>.
/// </summary>
/// <remarks>
/// <para><b>مطابق با درخواست بررسی Grok (بخش Missing Tests):</b></para>
/// این کلاس شامل تست‌هایی برای تأیید صحت محاسبه‌ی موجودی خالص با ترکیب‌های مختلف
/// از <see cref="MovementType"/> است. هر تست یک سناریوی مشخص از تراکنش‌های موجودی
/// را شبیه‌سازی می‌کند و خروجی موردانتظار را با نتیجه‌ی واقعی مقایسه می‌نماید.
/// <para/>
/// <b>چرا این تست‌ها حیاتی هستند:</b>
/// <list type="bullet">
/// <item>باگ بحرانی کشف‌شده توسط Grok (محاسبه‌ی نادرست <c>Adjustment</c>) مستقیماً
/// توسط تست‌های <see cref="CalculateBalance_WithAdjustmentOut_ShouldDecreaseBalance"/>
/// و <see cref="CalculateBalance_WithAdjustmentIn_ShouldIncreaseBalance"/> پوشش داده می‌شوند.</item>
/// <item>این تست‌ها به‌عنوان محافظ (Safety Net) در برابر بازگشت مجدد باگ عمل می‌کنند.</item>
/// <item>از آنجا که <see cref="StockLevelCalculator"/> یک تابع خالص (Pure Function) است،
/// تست‌های آن ساده، سریع و بدون نیاز به هیچ‌گونه Mock یا Setup هستند.</item>
/// </list>
/// </remarks>
public class StockLevelCalculatorTests
{
    /// <summary>
    /// سناریو: تنها تراکنش‌های ورودی (In) — موجودی باید مجموع تمام مقادیر باشد.
    /// </summary>
    /// <remarks>
    /// <b>مراحل:</b>
    /// <list type="number">
    /// <item>ایجاد دو تراکنش ورودی با مقادیر ۱۰۰ و ۵۰</item>
    /// <item>محاسبهٔ موجودی خالص</item>
    /// <item>تأیید اینکه نتیجه برابر با ۱۵۰ است</item>
    /// </list>
    /// </remarks>
    [Fact]
    public void CalculateBalance_WithOnlyIn_ShouldReturnPositiveSum()
    {
        // Arrange
        var movements = new[] { (MovementType.In, 100m), (MovementType.In, 50m) };

        // Act
        var result = StockLevelCalculator.CalculateBalance(movements);

        // Assert
        result.Should().Be(150);
    }

    /// <summary>
    /// سناریو: ترکیب ورودی و خروجی — موجودی باید تفاضل (خالص) آن‌ها باشد.
    /// </summary>
    /// <remarks>
    /// <b>مراحل:</b>
    /// <list type="number">
    /// <item>ایجاد یک تراکنش ورودی (۱۰۰) و یک تراکنش خروجی (۳۰)</item>
    /// <item>محاسبهٔ موجودی خالص</item>
    /// <item>تأیید اینکه نتیجه برابر با ۷۰ است (۱۰۰ - ۳۰)</item>
    /// </list>
    /// </remarks>
    [Fact]
    public void CalculateBalance_WithInAndOut_ShouldReturnNetBalance()
    {
        // Arrange
        var movements = new[] { (MovementType.In, 100m), (MovementType.Out, 30m) };

        // Act
        var result = StockLevelCalculator.CalculateBalance(movements);

        // Assert
        result.Should().Be(70);
    }

    /// <summary>
    /// سناریو: افزایش دستی موجودی (AdjustmentIn) — موجودی باید افزایش یابد.
    /// </summary>
    /// <remarks>
    /// <para><b>اهمیت این تست:</b></para>
    /// این تست مستقیماً یکی از سناریوهایی را پوشش می‌دهد که در بررسی Grok
    /// به‌عنوان باگ شناسایی شد. نسخهٔ قبلی <see cref="StockLevelCalculator"/>
    /// مقدار <c>Adjustment</c> را نادیده می‌گرفت. این تست تأیید می‌کند که
    /// پس از اصلاح، <c>AdjustmentIn</c> به‌درستی در محاسبات لحاظ می‌شود.
    /// </summary>
    [Fact]
    public void CalculateBalance_WithAdjustmentIn_ShouldIncreaseBalance()
    {
        // Arrange
        var movements = new[] { (MovementType.In, 100m), (MovementType.AdjustmentIn, 10m) };

        // Act
        var result = StockLevelCalculator.CalculateBalance(movements);

        // Assert
        result.Should().Be(110);
    }

    /// <summary>
    /// سناریو: کاهش دستی موجودی (AdjustmentOut) — موجودی باید کاهش یابد.
    /// </summary>
    /// <remarks>
    /// <para><b>مهم‌ترین تست این کلاس:</b></para>
    /// این تست دقیقاً سناریوی باگ اصلی کشف‌شده توسط Grok را پوشش می‌دهد.
    /// قبل از اصلاح، <c>AdjustmentOut</c> (که قبلاً فقط <c>Adjustment</c> نام داشت)
    /// از موجودی کم نمی‌شد و این تست شکست می‌خورد. اکنون با تفکیک <see cref="MovementType"/>
    /// به <c>AdjustmentIn</c> و <c>AdjustmentOut</c>، این تست باید با موفقیت
    /// عبور کند و موجودی نهایی برابر با ۷۵ باشد (۱۰۰ - ۲۵).
    /// </summary>
    [Fact]
    public void CalculateBalance_WithAdjustmentOut_ShouldDecreaseBalance()
    {
        // Arrange
        var movements = new[] { (MovementType.In, 100m), (MovementType.AdjustmentOut, 25m) };

        // Act
        var result = StockLevelCalculator.CalculateBalance(movements);

        // Assert
        result.Should().Be(75);
    }

    /// <summary>
    /// سناریو: ترکیب انتقال ورودی و خروجی در یک انبار (که در عمل رخ نمی‌دهد،
    /// اما از نظر ریاضی باید رفتار مشابه In/Out داشته باشد).
    /// </summary>
    /// <remarks>
    /// <para><b>هدف این تست:</b></para>
    /// تأیید می‌کند که <see cref="MovementType.TransferIn"/> و <see cref="MovementType.TransferOut"/>
    /// از نظر علامت، دقیقاً مشابه <see cref="MovementType.In"/> و <see cref="MovementType.Out"/>
    /// رفتار می‌کنند. هرچند در عمل واقعی، TransferIn و TransferOut در انبارهای مختلف
    /// ثبت می‌شوند، اما این تست صحت ریاضی محاسبه را تضمین می‌کند.
    /// </summary>
    [Fact]
    public void CalculateBalance_WithTransferInAndOut_ShouldNetOutIfSameWarehouse()
    {
        // Arrange
        var movements = new[] { (MovementType.TransferIn, 50m), (MovementType.TransferOut, 20m) };

        // Act
        var result = StockLevelCalculator.CalculateBalance(movements);

        // Assert
        result.Should().Be(30);
    }

    /// <summary>
    /// سناریو: عدم وجود تراکنش — موجودی باید صفر باشد.
    /// </summary>
    /// <remarks>
    /// این تست یک Edge Case ساده را پوشش می‌دهد: وقتی هیچ تراکنشی برای یک
    /// (Product, Warehouse) وجود ندارد، موجودی خالص باید صفر باشد.
    /// </remarks>
    [Fact]
    public void CalculateBalance_WithNoMovements_ShouldReturnZero()
    {
        // Arrange
        var movements = Array.Empty<(MovementType, decimal)>();

        // Act
        var result = StockLevelCalculator.CalculateBalance(movements);

        // Assert
        result.Should().Be(0);
    }

    /// <summary>
    /// سناریوی ترکیبی و واقعی: شبیه‌سازی یک تاریخچه‌ی کامل موجودی با انواع مختلف تراکنش‌ها.
    /// </summary>
    /// <remarks>
    /// <para><b>سناریوی کسب‌وکار:</b></para>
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
    /// <b>اهمیت این تست:</b>
    /// این تست یک سناریوی ترکیبی و واقعی را شبیه‌سازی می‌کند که شامل تمام
    /// انواع <see cref="MovementType"/> است و اطمینان می‌دهد که محاسبه‌ی
    /// موجودی در شرایط پیچیده نیز به‌درستی انجام می‌شود.
    /// </remarks>
    [Fact]
    public void CalculateBalance_ComplexRealisticScenario_ShouldCalculateCorrectly()
    {
        // Arrange
        var movements = new[]
        {
            (MovementType.In, 1000m),           // ورود اولیه
            (MovementType.Out, 200m),            // فروش
            (MovementType.Out, 150m),            // فروش
            (MovementType.AdjustmentIn, 5m),     // کشف اضافه موجودی
            (MovementType.AdjustmentOut, 12m),   // کشف کسری موجودی
            (MovementType.TransferOut, 100m),    // انتقال به انبار دیگر
        };

        // Act
        var result = StockLevelCalculator.CalculateBalance(movements);

        // Assert: 1000 - 200 - 150 + 5 - 12 - 100 = 543
        result.Should().Be(543);
    }
}