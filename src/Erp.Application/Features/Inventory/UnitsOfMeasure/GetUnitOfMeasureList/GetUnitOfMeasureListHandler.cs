using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.UnitsOfMeasure.GetUnitOfMeasureList;

/// <summary>
/// پردازشگر (Handler) برای <see cref="GetUnitOfMeasureListQuery"/> — دریافت لیست
/// واحدهای اندازه‌گیری شرکت جاری (به‌همراه واحدهای سراسری) برای استفاده در Dropdown/ComboBox.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۳ (واحدهای اندازه‌گیری) و بخش ۷.۱ (ایجاد کالا):</b></para>
/// <para><b>سناریوی اصلی:</b></para>
/// کاربر در فرم ایجاد یا ویرایش کالا، نیاز به انتخاب واحد پایه (BaseUnitOfMeasure)
/// از یک Dropdown دارد. این Query لیست تمام واحدهای اندازه‌گیری معتبر را
/// بازمی‌گرداند:
/// <list type="bullet">
/// <item><b>واحدهای سراسری (Global):</b> مانند «کیلوگرم»، «متر»، «عدد» —
/// که <c>TenantId = null</c> دارند و برای همهٔ شرکت‌ها قابل‌استفاده هستند.</item>
/// <item><b>واحدهای اختصاصی (Tenant-specific):</b> مانند «کارتن ۲۴تایی» —
/// که <c>TenantId = CurrentTenantId</c> دارند و فقط برای همان شرکت معنا دارند.</item>
/// </list>
/// <para/>
/// <b>نکتهٔ کلیدی معماری (فیلتر خودکار TenantId در DbContext):</b>
/// برخلاف بسیاری از Queryهای دیگر که نیاز به فیلتر دستی <c>TenantId</c> دارند،
/// این Handler <b>هیچ شرط فیلتر صریحی</b> برای واحدهای اندازه‌گیری اعمال نمی‌کند.
/// دلیل این کار، پیاده‌سازی <see cref="INullableTenantEntity"/> در <see cref="ErpDbContext"/>
/// (طبق سند ۱، بخش ۴.۲) است که به‌صورت خودکار شرط زیر را به تمام کوئری‌های
/// <see cref="UnitOfMeasure"/> اضافه می‌کند:
/// <para/>
/// <c>WHERE (TenantId IS NULL OR TenantId = @CurrentTenantId) AND IsDeleted = false</c>
/// <para/>
/// این مکانیزم به این معناست که:
/// <list type="bullet">
/// <item>توسعه‌دهنده <b>نیازی به یادآوری</b> شرط <c>TenantId</c> در هر Query ندارد.</item>
/// <item>امکان فراموشی فیلتر Tenant (که منجر به نشت داده بین شرکت‌ها می‌شود) به‌طور کامل از بین می‌رود.</item>
/// <item>کد تمیزتر و قابل‌نگهداری‌تر می‌شود (حذف تکرار شرط <c>TenantId</c> در تمام Handlerها).</item>
/// </list>
/// <para/>
/// <b>مقایسه با <see cref="GetCategoryListHandler"/>:</b>
/// <list type="bullet">
/// <item><see cref="GetCategoryListHandler"/>: از Global Query Filter استفاده می‌کند
/// (زیرا <see cref="ProductCategory"/> از <see cref="TenantEntity"/> ارث‌بری می‌کند).</item>
/// <item><see cref="GetUnitOfMeasureListHandler"/>: از <see cref="INullableTenantEntity"/>
/// استفاده می‌کند (زیرا <see cref="UnitOfMeasure"/> از <see cref="TenantEntity"/>
/// ارث‌بری نمی‌کند و <c>TenantId</c> nullable است).</item>
/// </list>
/// هر دو مکانیزم به یک نتیجه می‌رسند: کوئری‌ها فقط داده‌های مجاز (سراسری + اختصاصی)
/// را بازمی‌گردانند.
/// <para/>
/// <b>دسترسی و امنیت:</b>
/// همهٔ کاربران با مجوز <c>Product_View</c> یا <c>UnitOfMeasure_Manage</c>
/// می‌توانند لیست واحدها را مشاهده کنند. نیازی به <see cref="IResourceAccessChecker"/>
/// نیست زیرا واحدها به یک منبع خاص (مثل Warehouse) محدود نمی‌شوند.
/// </remarks>
public sealed class GetUnitOfMeasureListHandler(
    IApplicationDbContext dbContext)
    : IRequestHandler<GetUnitOfMeasureListQuery, Result<List<UnitOfMeasureOptionDto>>>
{
    /// <summary>
    /// اجرای منطق دریافت لیست واحدهای اندازه‌گیری (سراسری + اختصاصی).
    /// </summary>
    /// <param name="request">درخواست (Query) بدون پارامتر</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result{T}.Success"/> با لیستی از <see cref="UnitOfMeasureOptionDto"/>.
    /// در صورت شکست: <see cref="Result{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>جریان اجرا (Flow):</b></para>
    /// <list type="number">
    /// <item>بارگذاری تمام واحدهای اندازه‌گیری از دیتابیس (با فیلتر خودکار <see cref="INullableTenantEntity"/>).</item>
    /// <item>مرتب‌سازی بر اساس <c>Name</c> (به‌صورت صعودی) برای نمایش منظم در Dropdown.</item>
    /// <item>نگاشت به <see cref="UnitOfMeasureOptionDto"/> با انتخاب فقط فیلدهای موردنیاز (Id, Name, Symbol).</item>
    /// <item>بازگرداندن لیست به‌عنوان نتیجه (حتی اگر خالی باشد).</item>
    /// </list>
    /// <para/>
    /// <b>سناریوهای موفق (Success Scenarios):</b>
    /// <list type="bullet">
    /// <item>بارگذاری لیست واحدها برای Dropdown در فرم ایجاد کالای جدید.</item>
    /// <item>بارگذاری لیست واحدها برای Dropdown در فرم ویرایش کالا (با انتخاب واحد فعلی).</item>
    /// <item>بارگذاری لیست واحدها برای Dropdown در فرم ایجاد ProductUnitConversion.</item>
    /// <item>بارگذاری لیست واحدها برای فیلتر کردن یا نمایش در گزارش‌ها.</item>
    /// </list>
    /// <para/>
    /// <b>سناریوهای خطا (Error Scenarios):</b>
    /// <list type="bullet">
    /// <item><b>عدم وجود مجوز <c>Product_View</c> یا <c>UnitOfMeasure_Manage</c>:</b>
    /// این خطا توسط <see cref="AuthorizationMiddleware"/> (لایهٔ بالاتر) مدیریت می‌شود
    /// و به این Handler نمی‌رسد.</item>
    /// <item><b>خطا در اتصال به دیتابیس:</b> <see cref="DbException"/> یا <see cref="TimeoutException"/>
    /// پرتاب می‌شود و توسط <see cref="GlobalExceptionHandler"/> مدیریت می‌گردد.</item>
    /// </list>
    /// <para/>
    /// <b>Edge Cases پوشش‌داده‌شده:</b>
    /// <list type="bullet">
    /// <item><b>بدون واحد اندازه‌گیری:</b> لیست خالی (<c>new List&lt;UnitOfMeasureOptionDto&gt;()</c>) بازگردانده می‌شود.</item>
    /// <item><b>فقط واحدهای سراسری:</b> اگر شرکت هنوز واحد اختصاصی تعریف نکرده باشد،
    /// فقط واحدهای سراسری (مانند کیلوگرم، متر، عدد) نمایش داده می‌شوند.</item>
    /// <item><b>فقط واحدهای اختصاصی:</b> اگر واحدهای سراسری Seed نشده باشند (که معمولاً Seed می‌شوند)،
    /// فقط واحدهای اختصاصی نمایش داده می‌شوند.</item>
    /// <item><b>واحدهای غیرفعال (Soft Delete):</b> فیلتر خودکار <c>IsDeleted = false</c>
    /// (از <see cref="AuditableEntity"/>) واحدهای حذف‌شده را نمایش نمی‌دهد.</item>
    /// </list>
    /// <para/>
    /// <b>کارایی (Performance):</b>
    /// <list type="bullet">
    /// <item><b><see cref="AsNoTracking"/>:</b> غیرفعال‌سازی Change Tracker باعث کاهش
    /// مصرف حافظه و افزایش سرعت اجرا می‌شود (طبق Convention تثبیت‌شده در پروژه).</item>
    /// <item><b>Projection:</b> فقط فیلدهای موردنیاز (Id, Name, Symbol) از دیتابیس
    /// انتخاب می‌شوند (نه کل رکورد)، که پهنای باند و مصرف حافظه را بهینه می‌کند.</item>
    /// <item><b>OrderBy:</b> مرتب‌سازی بر اساس <c>Name</c> که احتمالاً با ایندکس مناسب
    /// در دیتابیس پشتیبانی می‌شود.</item>
    /// <item><b>مقیاس‌پذیری:</b> با توجه به تعداد کم واحدهای اندازه‌گیری (معمولاً کمتر از چند صد)،
    /// این Query بدون صفحه‌بندی (Pagination) عملکرد مناسبی دارد.</item>
    /// </list>
    /// <para/>
    /// <b>نکتهٔ معماری (عدم وجود <see cref="ITenantProvider"/> در این Handler):</b>
    /// برخلاف نسخه‌های قبلی که نیاز به تزریق <see cref="ITenantProvider"/> داشتند،
    /// این Handler از آن استفاده نمی‌کند زیرا فیلتر خودکار <see cref="INullableTenantEntity"/>
    /// در <see cref="ErpDbContext"/> به‌صورت خودکار <c>CurrentTenantId</c> را
    /// از <see cref="ITenantProvider"/> دریافت کرده و به کوئری اعمال می‌کند.
    /// این کار باعث کاهش وابستگی‌ها و ساده‌سازی کد شده است.
    /// </remarks>
    public async Task<Result<List<UnitOfMeasureOptionDto>>> Handle(
        GetUnitOfMeasureListQuery request,
        CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: بارگذاری تمام واحدهای اندازه‌گیری (با فیلتر خودکار)
        // ================================================================
        // ⚠️ توجه: فیلتر خودکار INullableTenantEntity در ErpDbContext
        // به‌صورت خودکار شرط زیر را اعمال می‌کند:
        //   WHERE (TenantId IS NULL OR TenantId = @CurrentTenantId)
        //   AND IsDeleted = false
        //
        // بنابراین این کوئری بدون نیاز به شرط صریح TenantId، هم واحدهای
        // سراسری و هم واحدهای اختصاصی شرکت جاری را بازمی‌گرداند.
        //
        // ⚠️ استفاده از AsNoTracking (طبق Convention تثبیت‌شده در پروژه):
        // این یک Query خالص است و هرگز SaveChanges صدا نمی‌زند، بنابراین
        // نیازی به Tracking توسط EF Core نیست.
        // ================================================================
        var units = await dbContext.UnitsOfMeasure
            .AsNoTracking() // ← بهینه‌سازی Performance
            .OrderBy(u => u.Name) // مرتب‌سازی بر اساس نام (برای نمایش منظم)
            .Select(u => new UnitOfMeasureOptionDto(
                u.Id,
                u.Name,
                u.Symbol)) // انتخاب فقط فیلدهای موردنیاز
            .ToListAsync(cancellationToken);

        // ================================================================
        // مرحله ۲: بازگرداندن لیست واحدها (حتی اگر خالی باشد)
        // ================================================================
        return Result<List<UnitOfMeasureOptionDto>>.Success(units);
    }
}