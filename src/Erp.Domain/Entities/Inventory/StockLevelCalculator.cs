namespace Erp.Domain.Entities.Inventory;

/// <summary>
/// محاسبه‌ی خالص موجودی از روی مجموعه‌ای از تراکنش‌های <see cref="StockMovement"/>.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۳ (موجودی و انبار) و اصلاحات ناشی از بررسی Grok:</b></para>
/// <list type="bullet">
/// <item>
/// <b>رفع باگ #۱ و #۴ (کشف‌شده توسط Grok):</b>
/// نسخه‌ی قبلی این تابع شامل یک شاخه‌ی <c>_ => 0</c> برای <see cref="MovementType.Adjustment"/>
/// (که در آن زمان به‌عنوان یک مقدار واحد وجود داشت) بود. این باعث می‌شد کاهش‌های دستی
/// موجودی هرگز در محاسبهٔ موجودی لحاظ نشوند و موجودی گزارش‌شده همیشه بیشتر از موجودی
/// واقعی باشد. این باگ مستقیماً منجر به فروش/مصرف بیش از حد موجودی واقعی می‌شد.
/// <para/>
/// با اصلاح <see cref="MovementType"/> و تفکیک آن به <c>AdjustmentIn</c> و <c>AdjustmentOut</c>،
/// این تابع اکنون هر دو سناریو (افزایش و کاهش) را به‌درستی مدیریت می‌کند.
/// </item>
/// <item>
/// <b>طراحی به‌عنوان Pure Function (تابع خالص):</b>
/// این تابع هیچ وابستگی خارجی (I/O، دیتابیس، سرویس‌های خارجی) ندارد و صرفاً بر اساس
/// ورودی (مجموعه‌ای از تراکنش‌ها) خروجی (موجودی خالص) را محاسبه می‌کند.
/// <para/>
/// <b>مزایای این طراحی:</b>
/// <list type="bullet">
/// <item>قابل‌تست‌بودن مستقل بدون نیاز به Mock یا Setup</item>
/// <item>قابلیت استفادهٔ مجدد در تمام Handlerهای لایهٔ Application</item>
/// <item>تفکیک مسئولیت‌ها (منطق محاسبه از لایهٔ دسترسی به داده جدا شده است)</item>
/// <item>عدم نیاز به تزریق وابستگی (DI) که باعث کاهش پیچیدگی و افزایش کارایی می‌شود</item>
/// </list>
/// </item>
/// <item>
/// <b>مقاوم‌سازی در برابر تغییرات آینده:</b>
/// در صورت افزودن یک <see cref="MovementType"/> جدید به سیستم، این تابع با یک
/// <see cref="ArgumentOutOfRangeException"/> شکست می‌خورد (به‌جای نادیده‌گرفتن بی‌صدای آن).
/// این رفتار تضمین می‌کند که توسعه‌دهنده بلافاصله از وجود یک مقدار جدید مطلع شود و
/// منطق محاسبه را به‌روزرسانی کند.
/// </item>
/// </list>
/// <para/>
/// <b>نحوه‌ی محاسبه:</b>
/// <list type="number">
/// <item>تراکنش‌های افزایشی (<c>In</c>, <c>TransferIn</c>, <c>AdjustmentIn</c>) با علامت مثبت (+) جمع می‌شوند.</item>
/// <item>تراکنش‌های کاهشی (<c>Out</c>, <c>TransferOut</c>, <c>AdjustmentOut</c>) با علامت منفی (-) جمع می‌شوند.</item>
/// <item>حاصل جمع، موجودی خالص را نشان می‌دهد.</item>
/// </list>
/// </remarks>
public static class StockLevelCalculator
{
    /// <summary>
    /// محاسبهٔ موجودی خالص از روی مجموعه‌ای از تراکنش‌های موجودی.
    /// </summary>
    /// <param name="movements">
    /// مجموعه‌ای از تاپل‌های <c>(MovementType, Quantity)</c> که هرکدام نشان‌دهندهٔ
    /// یک تراکنش موجودی هستند. <c>Quantity</c> همیشه مثبت و بر اساس واحد پایه‌ی کالا است.
    /// </param>
    /// <returns>
    /// موجودی خالص به‌صورت یک عدد اعشاری (<see cref="decimal"/>).
    /// مقدار مثبت نشان‌دهنده‌ی موجودی موجود، مقدار صفر نشان‌دهنده‌ی عدم موجودی،
    /// و مقدار منفی (که در عمل نباید رخ دهد) نشان‌دهنده‌ی موجودی منفی است.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// اگر یکی از <see cref="MovementType"/>ها در مجموعه‌ی ورودی، خارج از مقادیر
    /// شناخته‌شده باشد (یعنی یکی از ۶ مقدار تعریف‌شده در <see cref="MovementType"/>
    /// نباشد)، این استثنا پرتاب می‌شود.
    /// </exception>
    /// <remarks>
    /// <para><b>سناریوهای استفاده:</b></para>
    /// <list type="bullet">
    /// <item>
    /// <b>محاسبهٔ موجودی لحظه‌ای (Current Stock):</b>
    /// در <see cref="AdjustStockHandler"/> و <see cref="TransferStockHandler"/>
    /// برای بررسی کفایت موجودی قبل از انجام عملیات استفاده می‌شود.
    /// </item>
    /// <item>
    /// <b>گزارش‌گیری موجودی (Stock Report):</b>
    /// در کوئری‌های مربوط به نمایش موجودی هر کالا در انبارهای مختلف.
    /// </item>
    /// <item>
    /// <b>تست‌های واحد (Unit Tests):</b>
    /// به‌دلیل Pure Function بودن، به‌راحتی می‌توان آن را با مجموعه‌های مختلف
    /// از تراکنش‌ها تست کرد بدون نیاز به DbContext یا Mock.
    /// </item>
    /// </list>
    /// <para/>
    /// <b>Edge Cases:</b>
    /// <list type="bullet">
    /// <item><b>ورودی خالی:</b> مقدار <c>0</c> بازگردانده می‌شود.</item>
    /// <item><b>فقط تراکنش‌های افزایشی:</b> مجموع تمام مقادیر بازگردانده می‌شود.</item>
    /// <item><b>فقط تراکنش‌های کاهشی:</b> مجموع منفی تمام مقادیر بازگردانده می‌شود.</item>
    /// <item><b>ترکیب افزایش و کاهش:</b> موجودی خالص (تفاضل) محاسبه می‌شود.</item>
    /// <item><b>MovementType ناشناخته:</b> <see cref="ArgumentOutOfRangeException"/> پرتاب می‌شود.</item>
    /// </list>
    /// </remarks>
    public static decimal CalculateBalance(
        IEnumerable<(MovementType MovementType, decimal Quantity)> movements)
    {
        return movements.Sum(m => m.MovementType switch
        {
            // تراکنش‌های افزایشی (ورود به انبار) ← علامت مثبت
            MovementType.In or MovementType.TransferIn or MovementType.AdjustmentIn => m.Quantity,

            // تراکنش‌های کاهشی (خروج از انبار) ← علامت منفی
            MovementType.Out or MovementType.TransferOut or MovementType.AdjustmentOut => -m.Quantity,

            // در صورت برخورد با مقدار ناشناخته، بلافاصله شکست می‌خوریم (به‌جای نادیده‌گرفتن)
            // این کار از بروز باگ‌های خاموش و محاسبات اشتباه جلوگیری می‌کند
            _ => throw new ArgumentOutOfRangeException(
                nameof(movements),
                m.MovementType,
                "نوع حرکت موجودی ناشناخته است. لطفاً منطق محاسبه را برای MovementType جدید به‌روزرسانی کنید.")
        });
    }
}