using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.Stock.GetStockMovementHistory;

/// <summary>
/// پردازشگر (Handler) برای <see cref="GetStockMovementHistoryQuery"/> — دریافت
/// تاریخچهٔ کامل تراکنش‌های موجودی یک کالا در یک انبار مشخص.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۶ (گزارش کاردکس کالا - Stock Card Report):</b></para>
/// <para><b>سناریوی اصلی:</b></para>
/// کاربر نیاز به مشاهدهٔ تاریخچهٔ کامل تغییرات موجودی یک کالا در یک انبار خاص دارد.
/// این اطلاعات پایه‌ی گزارش «کاردکس کالا» است که در حسابداری و مدیریت انبار
/// برای پیگیری ورود/خروج‌ها و محاسبهٔ بهای تمام‌شده استفاده می‌شود.
/// <para/>
/// <b>کاربردها:</b>
/// <list type="bullet">
/// <item>گزارش کاردکس کالا برای نمایش در صفحهٔ جزئیات کالا</item>
/// <item>تحلیل تاریخچهٔ موجودی برای شناسایی الگوهای مصرف</item>
/// <item>بررسی تراکنش‌های اشتباه و اصلاحات (Reversal)</item>
/// <item>استفاده در ماژول حسابداری برای محاسبهٔ بهای تمام‌شدهٔ کالای فروش‌رفته (COGS)</item>
/// </list>
/// <para/>
/// <b>دسترسی و امنیت (طبق سند ۳، بخش ۸.۲ و سند ۲، بخش ۷.۵):</b>
/// این Query نیاز به مجوز <c>Permissions.Inventory.Stock_View</c> دارد.
/// همچنین کاربر باید به انبار موردنظر دسترسی خواندن داشته باشد (در Handler بررسی می‌شود).
/// <para/>
/// <b>نکتهٔ معماری (محاسبهٔ IsReversed در حافظه):</b>
/// <list type="bullet">
/// <item>
/// <b>چرا این چک "IsReversed" در حافظه (بعد از ToListAsync) انجام می‌شود،
/// نه یک Subquery جدا در SQL؟</b>
/// <para/>
/// تعداد تراکنش‌های یک (کالا، انبار) معمولاً محدود است (حداکثر چند هزار رکورد).
/// این روش ساده‌تر و خواناتر از یک LEFT JOIN پیچیده روی همان جدول است
/// و از نظر عملکرد برای این حجم داده، تفاوت محسوسی ندارد.
/// </item>
/// <item>
/// <b>محدودیت این روش:</b>
/// در صورت افزایش تعداد تراکنش‌ها به میلیون‌ها رکورد، این روش به‌دلیل بارگذاری
/// تمام داده‌ها در حافظه، کارایی مناسبی نخواهد داشت. در آن صورت، باید به
/// Subquery یا Window Function در SQL مهاجرت کرد.
/// </item>
/// </list>
/// <para/>
/// <b>Edge Cases پوشش‌داده‌شده:</b>
/// <list type="bullet">
/// <item><b>بدون تراکنش:</b> لیست خالی بازگردانده می‌شود.</item>
/// <item><b>تراکنش‌های برگشت‌خورده (Reversal):</b> فیلد <c>IsReversed</c> برای
/// تراکنش‌های اصلی <c>true</c> و برای خود تراکنش‌های Reversal <c>false</c> خواهد بود
/// (چون خود Reversal برگشت‌خورده محسوب نمی‌شود).</item>
/// <item><b>تراکنش‌های Reversal بدون RelatedMovementId:</b> در صورت وجود دادهٔ ناسازگار،
/// این تراکنش‌ها نادیده گرفته می‌شوند (چون <c>RelatedMovementId.HasValue</c> بررسی می‌شود).</item>
/// <item><b>Tenant Isolation:</b> Global Query Filter به‌صورت خودکار <c>TenantId</c>
/// را اعمال می‌کند و فقط تراکنش‌های شرکت جاری را بازمی‌گرداند.</item>
/// </list>
/// <para/>
/// <b>کارایی (Performance):</b>
/// <list type="bullet">
/// <item><b><see cref="AsNoTracking"/>:</b> غیرفعال‌سازی Change Tracker باعث کاهش
/// مصرف حافظه و افزایش سرعت اجرا می‌شود (طبق Convention پروژه).</item>
/// <item><b>OrderByDescending:</b> مرتب‌سازی از جدید به قدیم برای نمایش آخرین
/// تراکنش‌ها در ابتدای لیست (مناسب برای UI).</item>
/// <item><b>محاسبهٔ IsReversed در حافظه:</b> با استفاده از <see cref="HashSet{T}"/>
/// برای جستجوی O(1) بهینه شده است.</item>
/// <item><b>مقیاس‌پذیری:</b> در صورت افزایش تعداد تراکنش‌ها (بیش از ۱۰۰۰۰ رکورد)،
/// نیاز به صفحه‌بندی (Pagination) خواهد بود که در نسخه‌های بعدی قابل‌افزودن است.</item>
/// </list>
/// </remarks>
public sealed class GetStockMovementHistoryHandler(
    IApplicationDbContext dbContext,
    IResourceAccessChecker resourceAccessChecker)
    : IRequestHandler<GetStockMovementHistoryQuery, Result<List<StockMovementHistoryItemDto>>>
{
    /// <summary>
    /// اجرای منطق دریافت تاریخچهٔ تراکنش‌های موجودی.
    /// </summary>
    /// <param name="request">درخواست (Query) حاوی شناسهٔ کالا و انبار</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result{T}.Success"/> با لیستی از <see cref="StockMovementHistoryItemDto"/>.
    /// در صورت شکست: <see cref="Result{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    public async Task<Result<List<StockMovementHistoryItemDto>>> Handle(
        GetStockMovementHistoryQuery request,
        CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: بررسی دسترسی خواندن کاربر به انبار هدف
        // ================================================================
        // ⚠️ طبق سند ۲، بخش ۷.۵ (دسترسی سطح منبع)، حتی Queryهای خواندنی
        // نیز باید دسترسی کاربر را بررسی کنند تا از نشت اطلاعات (Data Leak)
        // بین کاربران و Tenantهای مختلف جلوگیری شود.
        // ================================================================
        var hasAccess = await resourceAccessChecker.HasAccessAsync(
            ResourceType.Warehouse,
            request.WarehouseId,
            requireWriteAccess: false, // فقط خواندن
            cancellationToken);

        if (!hasAccess)
            return Result<List<StockMovementHistoryItemDto>>.Failure("شما به این انبار دسترسی ندارید.");

        // ================================================================
        // مرحله ۲: بارگذاری تمام تراکنش‌های موجودی (Product, Warehouse)
        // ================================================================
        // ⚠️ توجه: Global Query Filter به‌صورت خودکار TenantId را اعمال می‌کند،
        // بنابراین نیازی به فیلتر کردن صریح TenantId نیست.
        // 
        // ⚠️ استفاده از AsNoTracking (طبق Convention پروژه):
        // این یک Query خالص است و هرگز SaveChanges صدا نمی‌زند، بنابراین
        // نیازی به Tracking توسط EF Core نیست.
        // 
        // ⚠️ OrderByDescending: مرتب‌سازی از جدید به قدیم برای نمایش آخرین
        // تراکنش‌ها در ابتدای لیست (مناسب برای UI).
        // ================================================================
        var movements = await dbContext.StockMovements
            .AsNoTracking() // ← بهینه‌سازی Performance
            .Where(m => m.ProductId == request.ProductId
                        && m.WarehouseId == request.WarehouseId)
            .OrderByDescending(m => m.CreatedAt) // مرتب‌سازی از جدید به قدیم
            .ToListAsync(cancellationToken);

        // ================================================================
        // مرحله ۳: محاسبهٔ شناسه‌های تراکنش‌های برگشت‌خورده (IsReversed)
        // ================================================================
        // ⚠️ چرا این چک در حافظه انجام می‌شود (نه یک Subquery در SQL)؟
        // 
        // تعداد تراکنش‌های یک (کالا، انبار) معمولاً محدود است (حداکثر چند هزار رکورد).
        // این روش ساده‌تر و خواناتر از یک LEFT JOIN پیچیده روی همان جدول است
        // و از نظر عملکرد برای این حجم داده، تفاوت محسوسی ندارد.
        // 
        // یک تراکنش برگشت‌خورده محسوب می‌شود اگر حداقل یک تراکنش با
        // ReferenceType.Reversal وجود داشته باشد که RelatedMovementId آن
        // برابر با Id این تراکنش باشد.
        // 
        // ⚠️ محدودیت این روش: در صورت افزایش تعداد تراکنش‌ها به میلیون‌ها رکورد،
        // این روش به‌دلیل بارگذاری تمام داده‌ها در حافظه، کارایی مناسبی نخواهد داشت.
        // در آن صورت، باید به Subquery یا Window Function در SQL مهاجرت کرد.
        // ================================================================
        var reversedIds = movements
            .Where(m => m.ReferenceType == ReferenceType.Reversal
                        && m.RelatedMovementId.HasValue)
            .Select(m => m.RelatedMovementId!.Value)
            .ToHashSet(); // ← استفاده از HashSet برای جستجوی O(1)

        // ================================================================
        // مرحله ۴: نگاشت به DTO و بازگرداندن نتیجه
        // ================================================================
        // ⚠️ تبدیل Enumها به رشته (ToString()) برای نمایش در UI.
        // فیلد IsReversed با استفاده از HashSet محاسبه می‌شود.
        // ================================================================
        var result = movements
            .Select(m => new StockMovementHistoryItemDto(
                m.Id,
                m.MovementType.ToString(), // تبدیل Enum به رشته (مانند "In", "Out")
                m.Quantity,
                m.ReferenceType.ToString(), // تبدیل Enum به رشته (مانند "PurchaseOrder", "Manual")
                m.CreatedAt,
                m.Note,
                reversedIds.Contains(m.Id) // آیا این تراکنش برگشت خورده است؟
            ))
            .ToList();

        // ================================================================
        // مرحله ۵: بازگرداندن لیست تاریخچه (حتی اگر خالی باشد)
        // ================================================================
        return Result<List<StockMovementHistoryItemDto>>.Success(result);
    }
}