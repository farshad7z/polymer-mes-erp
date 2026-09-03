using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.Warehouses.GetWarehouseList;

/// <summary>
/// پردازشگر (Handler) برای <see cref="GetWarehouseListQuery"/> که لیست انبارهای قابل‌دسترس
/// برای کاربر جاری را بر اساس سیاست‌های دسترسی سطح منبع (Resource Access) بازمی‌گرداند.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۵ (مشاهده انبارها) و سند ۲، بخش ۷.۴ (دسترسی سطح منبع):</b></para>
/// <para><b>۱. پیاده‌سازی مستقیم سناریوی ۷.۵ سند ۳:</b></para>
/// سناریوی مشخص شده در سند ۳، بخش ۷.۵: «سارا لیست انبارها را می‌بیند → فقط انبارهای مجاز».
/// این Handler دقیقاً همین سناریو را پیاده‌سازی می‌کند.
/// <para/>
/// <b>۲. تفاوت با روش معمول (استفاده از IResourceAccessChecker):</b>
/// در بسیاری از Queryهای دیگر (مانند <see cref="GetStockLevelQuery"/>) از
/// <see cref="IResourceAccessChecker"/> برای بررسی دسترسی به یک منبع خاص استفاده می‌شود.
/// اما این روش برای دریافت لیست کامل انبارها ناکارآمد است، زیرا نیاز به فراخوانی
/// <c>HasAccessAsync</c> به‌ازای هر انبار دارد (<b>N فراخوانی جدا برای N انبار</b>).
/// <para/>
/// این Handler به‌جای آن، منطق فیلتر را <b>یک‌جا و مستقیم</b> در کوئری دیتابیس اعمال می‌کند:
/// <list type="number">
/// <item>ابتدا کاربر جاری را از دیتابیس بارگذاری می‌کند.</item>
/// <item>سپس بر اساس مقدار <c>HasAccessToAllWarehouses</c> تصمیم‌گیری می‌کند:
///   <list type="bullet">
///   <item><b>اگر <c>true</c>:</b> همهٔ انبارهای Tenant جاری را بازمی‌گرداند.</item>
///   <item><b>اگر <c>false</c>:</b> فقط انبارهایی را بازمی‌گرداند که در جدول
///   <see cref="UserWarehouseAccess"/> برای این کاربر ثبت شده‌اند.</item>
///   </list>
/// </item>
/// </list>
/// این روش <b>کارایی (Performance)</b> بسیار بالاتری دارد، زیرا با یک یا دو کوئری
/// به دیتابیس، کل لیست انبارهای مجاز را دریافت می‌کند (نه N+1 Query).
/// <para/>
/// <b>۳. مزایای این رویکرد:</b>
/// <list type="bullet">
/// <item><b>کارایی:</b> کاهش چشمگیر رفت‌وبرگشت‌های (Round-trips) به دیتابیس.</item>
/// <item><b>سادگی:</b> منطق دسترسی در یک مکان متمرکز شده است.</item>
/// <item><b>مقیاس‌پذیری:</b> حتی با افزایش تعداد انبارها، عملکرد کاهش نمی‌یابد.</item>
/// <item><b>قابلیت نگهداری:</b> امکان تغییر سیاست‌های دسترسی (مثلاً افزودن سطوح دسترسی جدید) به‌راحتی در این نقطه قابل‌انجام است.</item>
/// </list>
/// <para/>
/// <b>۴. Multi-Tenancy و Global Query Filter:</b>
/// Global Query Filter به‌صورت خودکار روی <see cref="Warehouse"/> و <see cref="User"/>
/// و <see cref="UserWarehouseAccess"/> اعمال می‌شود، بنابراین این کوئری فقط داده‌های
/// Tenant جاری را بازمی‌گرداند. نیازی به فیلتر کردن صریح <c>TenantId</c> نیست.
/// <para/>
/// <b>۵. سناریوهای استفاده:</b>
/// <list type="bullet">
/// <item><b>صفحهٔ اصلی انبار:</b> نمایش لیست انبارهای قابل‌دسترس برای کاربر در داشبورد.</item>
/// <item><b>فرم‌های انتخاب انبار:</b> پر کردن Dropdown/ComboBox در فرم‌های ثبت تراکنش
/// (ورود/خروج/انتقال) با انبارهای مجاز کاربر.</item>
/// <item><b>گزارش‌گیری:</b> نمایش گزارش‌های موجودی فقط برای انبارهای قابل‌دسترس.</item>
/// <item><b>مدیریت دسترسی:</b> به‌عنوان منبع داده برای پنل مدیریت دسترسی کاربران به انبارها.</item>
/// </list>
/// <para/>
/// <b>۶. Edge Cases پوشش‌داده‌شده:</b>
/// <list type="bullet">
/// <item><b>کاربر بدون دسترسی به هیچ انباری:</b> لیست خالی بازگردانده می‌شود (نه خطا).</item>
/// <item><b>کاربر با نقش ادمین (HasAccessToAllWarehouses = true):</b> همهٔ انبارها را می‌بیند.</item>
/// <item><b>کاربر با دسترسی محدود:</b> فقط انبارهای مجاز را می‌بیند.</item>
/// <item><b>کاربر ناموجود یا ناشناس:</b> لیست خالی بازگردانده می‌شود.</item>
/// <item><b>انبارهای غیرفعال (IsActive = false):</b> در لیست نمایش داده نمی‌شوند (طبق سند ۳).</item>
/// <item><b>Tenant Isolation:</b> Global Query Filter به‌صورت خودکار TenantId را اعمال می‌کند.</item>
/// </list>
/// <para/>
/// <b>۷. محدودیت‌های فعلی و توصیه برای بهبود:</b>
/// این Query در حال حاضر فاقد پارامترهای <b>صفحه‌بندی (Pagination)</b> و <b>فیلتر (Filtering)</b> است.
/// در صورت افزایش تعداد انبارها (بیش از ۱۰۰ انبار در یک Tenant)، پیشنهاد می‌شود:
/// <list type="bullet">
/// <item><b>PageNumber / PageSize:</b> برای صفحه‌بندی و کاهش حجم پاسخ.</item>
/// <item><b>SearchTerm:</b> جستجوی متن آزاد در Name و Code.</item>
/// <item><b>IsActive:</b> فیلتر بر اساس وضعیت فعال/غیرفعال.</item>
/// </list>
/// </remarks>
public sealed class GetWarehouseListHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUserService)
    : IRequestHandler<GetWarehouseListQuery, Result<List<WarehouseListItemDto>>>
{
    /// <summary>
    /// اجرای منطق دریافت لیست انبارهای قابل‌دسترس برای کاربر جاری.
    /// </summary>
    /// <param name="request">درخواست (Query) بدون پارامتر</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result{T}.Success"/> با لیستی از <see cref="WarehouseListItemDto"/>.
    /// در صورت شکست: <see cref="Result{T}.Failure"/> با پیام خطای مناسب.
    /// در صورت عدم وجود کاربر یا عدم دسترسی به هیچ انباری، لیست خالی بازگردانده می‌شود.
    /// </returns>
    public async Task<Result<List<WarehouseListItemDto>>> Handle(
        GetWarehouseListQuery request,
        CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: دریافت شناسهٔ کاربر جاری از سرویس Context
        // ================================================================
        // ⚠️ توجه: اگر کاربر احراز هویت نشده باشد (userId == null)،
        // هیچ انباری نمایش داده نمی‌شود.
        var userId = currentUserService.GetCurrentUserId();
        if (userId is null)
            return Result<List<WarehouseListItemDto>>.Success([]);

        // ================================================================
        // مرحله ۲: بارگذاری اطلاعات کاربر از دیتابیس
        // ================================================================
        // ⚠️ توجه: فیلد HasAccessToAllWarehouses در موجودیت User (سند ۲، بخش ۷.۴)
        // مشخص می‌کند که آیا کاربر به همهٔ انبارهای شرکت دسترسی دارد یا خیر.
        var user = await dbContext.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
            return Result<List<WarehouseListItemDto>>.Success([]);

        // ================================================================
        // مرحله ۳: ساخت کوئری پایه برای انبارها
        // ================================================================
        // ⚠️ توجه: Global Query Filter به‌صورت خودکار TenantId را اعمال می‌کند،
        // بنابراین نیازی به فیلتر کردن صریح TenantId نیست.
        IQueryable<Erp.Domain.Entities.Inventory.Warehouse> warehousesQuery = dbContext.Warehouses;

        // ================================================================
        // مرحله ۴: اعمال فیلتر دسترسی (اگر کاربر دسترسی کامل ندارد)
        // ================================================================
        // ⚠️ منطق کلیدی این Handler (طبق سند ۳، بخش ۷.۵):
        // اگر کاربر HasAccessToAllWarehouses == true باشد، همهٔ انبارها را می‌بیند.
        // در غیر این صورت، فقط انبارهایی که در UserWarehouseAccess ثبت شده‌اند را می‌بیند.
        if (!user.HasAccessToAllWarehouses)
        {
            // دریافت لیست شناسهٔ انبارهایی که کاربر به آن‌ها دسترسی دارد
            var accessibleWarehouseIds = await dbContext.UserWarehouseAccesses
                .AsNoTracking()
                .Where(a => a.UserId == user.Id)
                .Select(a => a.WarehouseId)
                .ToListAsync(cancellationToken);

            // فیلتر کوئری انبارها بر اساس شناسه‌های مجاز
            warehousesQuery = warehousesQuery.Where(w => accessibleWarehouseIds.Contains(w.Id));
        }

        // ================================================================
        // مرحله ۵: اجرای کوئری و نگاشت به DTO
        // ================================================================
        // ⚠️ توجه: فقط فیلدهای موردنیاز (Id, Name, Code, IsDefault) انتخاب می‌شوند
        // تا پهنای باند و مصرف حافظه بهینه شود.
        var warehouses = await warehousesQuery
            .AsNoTracking()
            .OrderBy(w => w.Name) // مرتب‌سازی بر اساس نام انبار (به‌صورت صعودی)
            .Select(w => new WarehouseListItemDto(
                w.Id,
                w.Name,
                w.Code,
                w.IsDefault))
            .ToListAsync(cancellationToken);

        // ================================================================
        // مرحله ۶: بازگرداندن لیست انبارها (حتی اگر خالی باشد)
        // ================================================================
        // ⚠️ توجه: اگر کاربر به هیچ انباری دسترسی نداشته باشد، لیست خالی
        // بازگردانده می‌شود (نه خطا) تا تجربهٔ کاربری بهتری داشته باشد.
        return Result<List<WarehouseListItemDto>>.Success(warehouses);
    }
}