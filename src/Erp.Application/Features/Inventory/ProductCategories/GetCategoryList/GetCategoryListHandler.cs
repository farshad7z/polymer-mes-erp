using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.ProductCategories.GetCategoryList;

/// <summary>
/// پردازشگر (Handler) برای <see cref="GetCategoryListQuery"/> — دریافت لیست
/// دسته‌بندی‌های کالاهای شرکت جاری برای استفاده در Dropdown/ComboBox.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۱ (ایجاد کالا) و سند ۳، بخش ۳ (دسته‌بندی کالاها):</b></para>
/// <para><b>سناریوی اصلی:</b></para>
/// کاربر در فرم ایجاد یا ویرایش کالا، نیاز به انتخاب دسته‌بندی از یک Dropdown دارد.
/// این Query لیست تمام دسته‌بندی‌های شرکت جاری را به‌صورت فلت (Flat) بازمی‌گرداند
/// تا در کامپوننت‌های UI (مانند MudSelect) استفاده شود.
/// <para/>
/// <b>چرا <see cref="AsNoTracking"/> اینجا استفاده شده است؟</b>
/// طبق Convention تثبیت‌شده در این پروژه، تمام Queryهای خالص (خواندنی) باید از
/// <see cref="AsNoTracking"/> استفاده کنند تا:
/// <list type="bullet">
/// <item>از ایجاد Change Tracker اضافی در EF Core جلوگیری شود.</item>
/// <item>کارایی (Performance) بهینه شود (کاهش مصرف حافظه و CPU).</item>
/// <item>از ذخیره‌سازی ناخواسته (که در Queryها رخ نمی‌دهد) جلوگیری شود.</item>
/// </list>
/// <para/>
/// <b>دسترسی و امنیت:</b>
/// دسته‌بندی‌های کالا (<see cref="ProductCategory"/>) موجودیت‌های سطح Tenant هستند
/// و همهٔ کاربران با مجوز <c>Product_View</c> یا <c>Category_Manage</c>
/// می‌توانند لیست آن‌ها را مشاهده کنند. نیازی به <see cref="IResourceAccessChecker"/>
/// نیست زیرا دسته‌بندی‌ها به یک منبع خاص (مثل Warehouse) محدود نمی‌شوند.
/// <para/>
/// <b>Multi-Tenancy و Soft Delete:</b>
/// Global Query Filter به‌صورت خودکار روی <see cref="ProductCategory"/> اعمال می‌شود:
/// <list type="bullet">
/// <item><b>Tenant Isolation:</b> فقط دسته‌بندی‌های <c>TenantId == CurrentTenantId</c> بازگردانده می‌شوند.</item>
/// <item><b>Soft Delete:</b> دسته‌بندی‌های حذف‌شده (<c>IsDeleted = true</c>) نمایش داده نمی‌شوند.</item>
/// </list>
/// </remarks>
public sealed class GetCategoryListHandler(
    IApplicationDbContext dbContext)
    : IRequestHandler<GetCategoryListQuery, Result<List<CategoryOptionDto>>>
{
    /// <summary>
    /// اجرای منطق دریافت لیست دسته‌بندی‌ها.
    /// </summary>
    /// <param name="request">درخواست (Query) بدون پارامتر</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result{T}.Success"/> با لیستی از <see cref="CategoryOptionDto"/>.
    /// در صورت شکست: <see cref="Result{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>جریان اجرا (Flow):</b></para>
    /// <list type="number">
    /// <item>بارگذاری تمام دسته‌بندی‌های شرکت جاری از دیتابیس با <see cref="AsNoTracking"/>.</item>
    /// <item>مرتب‌سازی بر اساس <c>Name</c> (به‌صورت صعودی) برای نمایش منظم در Dropdown.</item>
    /// <item>نگاشت به <see cref="CategoryOptionDto"/> با انتخاب فقط فیلدهای موردنیاز (Id, Name, ParentCategoryId).</item>
    /// <item>بازگرداندن لیست به‌عنوان نتیجه (حتی اگر خالی باشد).</item>
    /// </list>
    /// <para/>
    /// <b>سناریوهای موفق (Success Scenarios):</b>
    /// <list type="bullet">
    /// <item>بارگذاری لیست دسته‌بندی‌ها برای Dropdown در فرم ایجاد کالای جدید.</item>
    /// <item>بارگذاری لیست دسته‌بندی‌ها برای Dropdown در فرم ویرایش کالا (با انتخاب دسته‌بندی فعلی).</item>
    /// <item>بارگذاری لیست دسته‌بندی‌ها برای فیلتر کردن کالاها در صفحهٔ لیست.</item>
    /// </list>
    /// <para/>
    /// <b>سناریوهای خطا (Error Scenarios):</b>
    /// <list type="bullet">
    /// <item><b>عدم وجود مجوز <c>Product_View</c> یا <c>Category_Manage</c>:</b>
    /// این خطا توسط <see cref="AuthorizationMiddleware"/> (لایهٔ بالاتر) مدیریت می‌شود
    /// و به این Handler نمی‌رسد.</item>
    /// <item><b>خطا در اتصال به دیتابیس:</b> <see cref="DbException"/> یا <see cref="TimeoutException"/>
    /// پرتاب می‌شود و توسط <see cref="GlobalExceptionHandler"/> مدیریت می‌گردد.</item>
    /// </list>
    /// <para/>
    /// <b>Edge Cases پوشش‌داده‌شده:</b>
    /// <list type="bullet">
    /// <item><b>بدون دسته‌بندی:</b> لیست خالی (<c>new List&lt;CategoryOptionDto&gt;()</c>) بازگردانده می‌شود.</item>
    /// <item><b>دسته‌بندی‌های سطح اول و زیرمجموعه:</b> هر دو در یک لیست فلت بازگردانده می‌شوند
    /// و با <c>ParentCategoryId</c> قابل‌تشخیص هستند (در صورت نیاز به ساختار درختی).</item>
    /// <item><b>نام‌های تکراری:</b> این Query نام‌های تکراری را بررسی نمی‌کند (این کار در لایهٔ
    /// Business (Handlerهای Create/Update) انجام می‌شود).</item>
    /// <item><b>دسته‌بندی‌های غیرفعال (Soft Delete):</b> با توجه به Global Query Filter،
    /// دسته‌بندی‌های حذف‌شده نمایش داده نمی‌شوند.</item>
    /// <item><b>Tenant Isolation:</b> Global Query Filter به‌صورت خودکار <c>TenantId</c>
    /// را اعمال می‌کند و فقط دسته‌بندی‌های شرکت جاری را بازمی‌گرداند.</item>
    /// </list>
    /// <para/>
    /// <b>کارایی (Performance):</b>
    /// <list type="bullet">
    /// <item><b><see cref="AsNoTracking"/>:</b> غیرفعال‌سازی Change Tracker باعث کاهش
    /// مصرف حافظه و افزایش سرعت اجرا می‌شود (طبق Convention تثبیت‌شده در پروژه).</item>
    /// <item><b>Projection:</b> فقط فیلدهای موردنیاز (Id, Name, ParentCategoryId)
    /// از دیتابیس انتخاب می‌شوند (نه کل رکورد)، که پهنای باند و مصرف حافظه را بهینه می‌کند.</item>
    /// <item><b>OrderBy:</b> مرتب‌سازی بر اساس <c>Name</c> که احتمالاً با ایندکس مناسب
    /// در دیتابیس پشتیبانی می‌شود.</item>
    /// <item><b>مقیاس‌پذیری:</b> با توجه به تعداد کم دسته‌بندی‌ها (معمولاً کمتر از چند هزار)،
    /// این Query بدون صفحه‌بندی (Pagination) عملکرد مناسبی دارد.</item>
    /// </list>
    /// </remarks>
    public async Task<Result<List<CategoryOptionDto>>> Handle(
        GetCategoryListQuery request,
        CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: بارگذاری تمام دسته‌بندی‌های شرکت جاری
        // ================================================================
        // ⚠️ توجه: Global Query Filter به‌صورت خودکار روی ProductCategory اعمال می‌شود:
        // 1. TenantId == CurrentTenantId (Tenant Isolation)
        // 2. IsDeleted == false (Soft Delete)
        // بنابراین نیازی به فیلتر کردن صریح این موارد نیست.
        //
        // ⚠️ استفاده از AsNoTracking (طبق Convention تثبیت‌شده در پروژه):
        // این یک Query خالص است و هرگز SaveChanges صدا نمی‌زند، بنابراین
        // نیازی به Tracking توسط EF Core نیست. AsNoTracking باعث:
        // - کاهش مصرف حافظه (Change Tracker غیرفعال می‌شود)
        // - افزایش سرعت اجرا (عدم نیاز به نگهداری Snapshot)
        // - جلوگیری از ذخیره‌سازی ناخواسته
        // ================================================================
        var categories = await dbContext.ProductCategories
            .AsNoTracking() // ← بهینه‌سازی Performance (طبق Convention پروژه)
            .OrderBy(c => c.Name) // مرتب‌سازی بر اساس نام (برای نمایش منظم)
            .Select(c => new CategoryOptionDto(
                c.Id,
                c.Name,
                c.ParentCategoryId)) // انتخاب فقط فیلدهای موردنیاز
            .ToListAsync(cancellationToken);

        // ================================================================
        // مرحله ۲: بازگرداندن لیست دسته‌بندی‌ها (حتی اگر خالی باشد)
        // ================================================================
        return Result<List<CategoryOptionDto>>.Success(categories);
    }
}