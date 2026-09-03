using Erp.Application.Features.Inventory.Stock.AdjustStock;
using Erp.IntegrationTests.Fixtures;
using FluentAssertions;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Erp.IntegrationTests.Inventory;



/// <summary>
/// تست‌های Integration واقعی برای بررسی رفتار Concurrency در تنظیم موجودی (AdjustStock) — طبق سند ۳، بخش ۷.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷ (سناریوهای دقیق) و سند ۱، بخش ۶ (Idempotency و Concurrency):</b></para>
/// <para><b>۱. سناریوی اصلی:</b></para>
/// شبیه‌سازی دو درخواست هم‌زمان برای کاهش موجودی یک کالا در یک انبار، در حالی که موجودی اولیه برای پوشش دادن مجموع هر دو درخواست کافی نیست. این تست تضمین می‌کند که سیستم از منفی شدن موجودی (Negative Stock) جلوگیری می‌کند.
/// <para/>
/// <b>۲. تصمیمات معماری (Why):</b>
/// <list type="bullet">
/// <item><b>استفاده از Task.WhenAll:</b> برای شبیه‌سازی واقعی Race Condition، دو تراکنش باید دقیقاً به‌صورت هم‌زمان (Concurrent) اجرا شوند، نه به‌صورت متوالی (Sequential).</item>
/// <item><b>استفاده از Scopeهای مجزا (CreateScope):</b> هر درخواست باید یک DbContext و UnitOfWork کاملاً مستقل داشته باشد تا رفتار واقعی درخواست‌های HTTP هم‌زمان در Production شبیه‌سازی شود.</item>
/// <item><b>تکیه بر IsolationLevel.Serializable و Retry:</b> این تست صحت عملکرد TransactionBehavior (که در لایه Application پیاده‌سازی شده) را در مدیریت Serialization Failures و Retry منطقی تأیید می‌کند.</item>
/// </list>
/// <para/>
/// <b>۳. نکات امنیتی و Multi-Tenancy:</b>
/// <list type="bullet">
/// <item>Fixture زیرساختی تضمین می‌کند که داده‌های تست در Tenant ایزوله‌شده‌ی تست ایجاد شده‌اند و Global Query Filterها به‌درستی عمل می‌کنند تا نشتی داده بین مستأجرین رخ ندهد.</item>
/// </list>
/// <para/>
/// <b>۴. Edge Cases پوشش‌داده‌شده:</b>
/// <list type="bullet">
/// <item><b>کاهش موجودی بیش از حد مجاز به‌صورت هم‌زمان:</b> تضمین می‌کند که فقط یک تراکنش موفق می‌شود و تراکنش دوم با خطای Business (موجودی ناکافی) مواجه می‌شود.</item>
/// </list>
/// <para/>
/// <b>۵. وابستگی‌ها و محدودیت‌ها:</b>
/// این تست به یک پایگاه داده واقعی (مثلاً Testcontainers PostgreSQL) وابسته است و با In-Memory Provider کار نمی‌کند، زیرا EF Core In-Memory Provider سطح ایزولاسیون تراکنش‌ها (Transaction Isolation) را شبیه‌سازی نمی‌کند.
/// </remarks>
public sealed class StockConcurrencyTests(InventoryTestFixture fixture) : IClassFixture<InventoryTestFixture>
{
    /// <summary>
    /// بررسی رفتار سیستم در هنگام دو درخواست هم‌زمان برای کاهش موجودی که مجموع آن‌ها از موجودی اولیه بیشتر است.
    /// </summary>
    /// <remarks>
    /// <para><b>سناریوی موفق (برای یکی از درخواست‌ها):</b></para>
    /// <list type="number">
    /// <item>موجودی اولیه ۱۰۰ واحد در نظر گرفته می‌شود (توسط Fixture).</item>
    /// <item>دو درخواست کاهش ۷۰ واحدی به‌صورت هم‌زمان ارسال می‌شوند.</item>
    /// <item>تراکنش اول موفق می‌شود و موجودی را به ۳۰ کاهش می‌دهد.</item>
    /// <item>تراکنش دوم، به دلیل مکانیزم Concurrency Control (Serializable Isolation) یا بررسی مجدد موجودی در Handler، با خطای "موجودی ناکافی" مواجه شده و Result.Failure باز می‌گرداند.</item>
    /// </list>
    /// <para/>
    /// <b>سناریوی خطا:</b>
    /// <list type="bullet">
    /// <item><b>شکست در Concurrency Control:</b> اگر هر دو درخواست موفق شوند، موجودی نهایی -۴۰ خواهد شد که یک باگ بحرانی مالی/انبارداری است.</item>
    /// </list>
    /// <para/>
    /// <b>Edge Cases:</b>
    /// <list type="bullet">
    /// <item><b>تست با In-Memory Database:</b> این تست عمداً برای اجرا روی دیتابیس واقعی (PostgreSQL) طراحی شده است، زیرا تست‌های هم‌زمانی روی دیتابیس درون‌حافظه‌ای بی‌معنی و گمراه‌کننده است.</item>
    /// </list>
    /// </remarks>
    [Fact]
    public async Task AdjustStock_TwoSimultaneousDecreases_ShouldNotAllowNegativeStock()
    {
        // ================================================================
        // مرحله ۱: ایجاد Scopeهای مستقل برای شبیه‌سازی درخواست‌های هم‌زمان
        // ================================================================
        // هر Scope یک DbContext و UnitOfWork کاملاً مجزا ایجاد می‌کند. این کار
        // رفتار واقعی دو درخواست HTTP موازی را که هرکدام Connection و Transaction
        // مستقل دارند، دقیقاً شبیه‌سازی می‌کند.
        // ================================================================
        using var scope1 = fixture.ServiceProvider.CreateScope();
        using var scope2 = fixture.ServiceProvider.CreateScope();

        var sender1 = scope1.ServiceProvider.GetRequiredService<ISender>();
        var sender2 = scope2.ServiceProvider.GetRequiredService<ISender>();

        // ================================================================
        // مرحله ۲: تعریف دستورات کاهش موجودی با مقادیر بحرانی
        // ================================================================
        // موجودی اولیه ۱۰۰ است. هر دو درخواست تلاش می‌کنند ۷۰ واحد کم کنند.
        // مجموع درخواست‌ها (۱۴۰) از موجودی (۱۰۰) بیشتر است تا Race Condition
        // و نیاز به Concurrency Control به چالش کشیده شود.
        // ================================================================
        var command1 = new AdjustStockCommand(
            fixture.TestProductId, fixture.TestWarehouseId, null, 70, IsIncrease: false, "کاهش همزمان #۱");
        var command2 = new AdjustStockCommand(
            fixture.TestProductId, fixture.TestWarehouseId, null, 70, IsIncrease: false, "کاهش همزمان #۲");

        // ================================================================
        // مرحله ۳: اجرای هم‌زمان (Concurrent) برای تحریک Race Condition
        // ================================================================
        // استفاده از Task.WhenAll به‌جای await متوالی، تضمین می‌کند که هر دو
        // تراکنش تقریباً در یک لحظه شروع می‌شوند. این تنها راه معتبر برای
        // تست واقعی مکانیزم‌های IsolationLevel و Retry در لایه زیرساخت است.
        // ================================================================
        var results = await Task.WhenAll(
            sender1.Send(command1),
            sender2.Send(command2));

        // ================================================================
        // مرحله ۴: اعتبارسنجی نتیجه (فقط یک موفقیت مجاز است)
        // ================================================================
        // طبق منطق AdjustStockHandler و TransactionBehavior، دومین تراکنشی
        // که سعی در Commit دارد، باید با موجودی به‌روزشده (۳۰) مواجه شود و
        // به‌دلیل ناکافی بودن موجودی، Result.Failure بازگرداند.
        // ================================================================
        var successCount = results.Count(r => r.IsSuccess);
        successCount.Should().Be(1, "فقط یکی از دو کاهش هم‌زمان باید موفق شود؛ در غیر این صورت موجودی منفی می‌شود که ناقض قوانین دامنه است.");

        // ⚠️ توجه: این Assertion حیاتی‌ترین بخش تست است و مستقیماً باگ
        // کشف‌شده در بازبینی معماری را هدف قرار می‌دهد.

        // ================================================================
        // مرحله ۵: تأیید نهایی موجودی در یک Scope کاملاً جدید و ایزوله
        // ================================================================
        // برای اطمینان از اینکه داده‌ها واقعاً در دیتابیس Commit شده‌اند و
        // کش سطح اول (First-Level Cache) نتیجه را تحریف نکرده است، یک Scope
        // جدید برای خواندن وضعیت نهایی موجودی ایجاد می‌شود.
        // ================================================================
        using var verificationScope = fixture.ServiceProvider.CreateScope();
        var verificationSender = verificationScope.ServiceProvider.GetRequiredService<ISender>();
        var finalStockResult = await verificationSender.Send(
            new Erp.Application.Features.Inventory.Stock.GetStockLevel.GetStockLevelQuery(
                fixture.TestProductId, fixture.TestWarehouseId));

        finalStockResult.Value.Should().BeGreaterThanOrEqualTo(0, "موجودی هرگز نباید منفی شود (قانون طلایی انبارداری).");
        finalStockResult.Value.Should().Be(30, "۱۰۰ (موجودی اولیه) - ۷۰ (یک کاهش موفق) = ۳۰");
    }
}