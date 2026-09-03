using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.Products.GetProductList;

/// <summary>
/// پردازشگر (Handler) برای <see cref="GetProductListQuery"/> که لیست تمام کالاهای شرکت جاری
/// را به‌همراه اطلاعات دسته‌بندی بازمی‌گرداند.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۴ (مشاهده کالاها) و سند ۲، بخش ۷ (مدیریت دسترسی):</b></para>
/// <para><b>۱. عدم نیاز به <see cref="IResourceAccessChecker"/> (تفاوت با <see cref="GetStockLevelQuery"/>):</b></para>
/// طبق سند ۳، <see cref="Product"/> یک Entity <b>Scoped به یک منبع خاص</b> (مانند Warehouse) نیست.
/// کالا خودش «مکان‌دار» نیست و به یک انبار خاص تعلق ندارد؛ فقط موجودی‌اش در
/// <see cref="StockMovement"/> به یک <see cref="Warehouse"/> مرتبط می‌شود.
/// <para/>
/// بنابراین مشاهدهٔ لیست کالاها برای هر کاربری که مجوز <c>Inventory.Product.View</c>
/// را داشته باشد، مجاز است، مستقل از اینکه به کدام انبارها دسترسی دارد.
/// در مقابل، <see cref="GetStockLevelQuery"/> نیاز به <see cref="IResourceAccessChecker"/>
/// دارد زیرا موجودی یک کالا به یک انبار خاص <b>Scoped</b> است و کاربر باید به آن انبار
/// دسترسی داشته باشد تا بتواند موجودی آن را مشاهده کند.
/// <para/>
/// <b>۲. Multi-Tenancy و Global Query Filter:</b>
/// Global Query Filter به‌صورت خودکار روی <see cref="Product"/> و <see cref="ProductCategory"/>
/// اعمال می‌شود، بنابراین این کوئری فقط کالاها و دسته‌بندی‌های Tenant جاری را بازمی‌گرداند.
/// نیازی به فیلتر کردن صریح <c>TenantId</c> نیست.
/// <para/>
/// <b>۳. محدودیت‌های فعلی و توصیه برای بهبود در آینده (مقیاس‌پذیری):</b>
/// این Query در حال حاضر فاقد پارامترهای <b>صفحه‌بندی (Pagination)</b>، <b>فیلتر (Filtering)</b>
/// و <b>مرتب‌سازی (Sorting)</b> است. این طراحی برای تعداد کم کالاها (چند صد تا چند هزار)
/// مناسب است، اما در یک ERP واقعی با ده‌ها هزار کالا، عملکرد (Performance) به‌شدت کاهش
/// می‌یابد و بار اضافی بر روی سرور و شبکه تحمیل می‌شود.
/// <para/>
/// <b>توصیه برای بهبود:</b>
/// <list type="bullet">
/// <item><b>صفحه‌بندی (Pagination):</b> افزودن <c>PageNumber</c> و <c>PageSize</c> به Query
/// برای کاهش حجم پاسخ و بهبود عملکرد.</item>
/// <item><b>جستجو (Search):</b> پارامتر <c>SearchTerm</c> برای جستجوی متن آزاد در Sku، Name و Barcode.</item>
/// <item><b>فیلتر (Filter):</b> پارامترهای <c>CategoryId</c> و <c>IsActive</c> برای فیلتر کردن نتایج.</item>
/// <item><b>مرتب‌سازی (Sorting):</b> پارامترهای <c>SortBy</c> و <c>SortDirection</c> برای مرتب‌سازی بر اساس فیلدهای مختلف.</item>
/// </list>
/// </remarks>
public sealed class GetProductListHandler(
    IApplicationDbContext dbContext)
    : IRequestHandler<GetProductListQuery, Result<List<ProductListItemDto>>>
{
    /// <summary>
    /// اجرای منطق دریافت لیست کالاها.
    /// </summary>
    /// <param name="request">درخواست (Query) بدون پارامتر</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result{T}.Success"/> با لیستی از <see cref="ProductListItemDto"/>.
    /// در صورت شکست: <see cref="Result{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>سناریوهای موفق (Success Scenarios):</b></para>
    /// <list type="bullet">
    /// <item>نمایش لیست کالاها در صفحهٔ اصلی ماژول انبار برای کاربران با مجوز <c>Inventory.Product.View</c>.</item>
    /// <item>پر کردن Dropdown/ComboBox برای انتخاب کالا در فرم‌های مختلف (ثبت سفارش، تنظیم موجودی، ...).</item>
    /// <item>استفاده در گزارش‌های مدیریتی برای نمایش وضعیت کلی کالاها.</item>
    /// <item>صادرات لیست کالاها به Excel/CSV برای تحلیل‌های خارج از سیستم.</item>
    /// </list>
    /// <para/>
    /// <b>سناریوهای خطا (Error Scenarios):</b>
    /// <list type="bullet">
    /// <item><b>عدم وجود مجوز <c>Inventory.Product.View</c>:</b> این خطا توسط
    /// <see cref="AuthorizationMiddleware"/> (لایهٔ بالاتر) مدیریت می‌شود و به این Handler نمی‌رسد.</item>
    /// <item><b>خطا در اتصال به دیتابیس:</b> <see cref="DbException"/> یا <see cref="TimeoutException"/>
    /// پرتاب می‌شود و توسط <see cref="GlobalExceptionHandler"/> مدیریت می‌گردد.</item>
    /// </list>
    /// <para/>
    /// <b>Edge Cases پوشش‌داده‌شده:</b>
    /// <list type="bullet">
    /// <item><b>بدون کالا:</b> لیست خالی (<c>new List&lt;ProductListItemDto&gt;()</c>) بازگردانده می‌شود.</item>
    /// <item><b>دسته‌بندی بدون کالا:</b> در خروجی ظاهر نمی‌شود (چون JOIN فقط کالاهای دارای دسته‌بندی را برمی‌گرداند).</item>
    /// <item><b>کالاهای غیرفعال (IsActive = false):</b> همچنان در لیست نمایش داده می‌شوند (برای امکان فیلتر توسط کاربر).</item>
    /// <item><b>Tenant Isolation:</b> Global Query Filter به‌صورت خودکار TenantId را اعمال می‌کند.</item>
    /// </list>
    /// <para/>
    /// <b>جزئیات پیاده‌سازی کوئری:</b>
    /// <list type="number">
    /// <item>بارگذاری تمام کالاهای Tenant جاری از دیتابیس.</item>
    /// <item>مرتب‌سازی بر اساس <c>Name</c> (به‌صورت صعودی).</item>
    /// <item>JOIN با جدول <see cref="ProductCategory"/> برای دریافت نام دسته‌بندی.</item>
    /// <item>انتخاب فیلدهای موردنیاز و نگاشت به <see cref="ProductListItemDto"/>.</item>
    /// <item>بازگرداندن لیست به‌عنوان نتیجه.</item>
    /// </list>
    /// <para/>
    /// <b>کارایی (Performance):</b>
    /// <list type="bullet">
    /// <item>فقط فیلدهای موردنیاز (Id, Sku, Name, CategoryName, IsActive) انتخاب می‌شوند
    /// (نه کل رکورد)، که پهنای باند و مصرف حافظه را بهینه می‌کند.</item>
    /// <item>استفاده از <c>OrderBy</c> روی <c>Name</c> که احتمالاً با ایندکس مناسب
    /// در دیتابیس پشتیبانی می‌شود.</item>
    /// <item>⚠️ در صورت افزایش تعداد کالاها (بیش از ۱۰۰۰۰ رکورد)، این کوئری بدون
    /// صفحه‌بندی (Pagination) کند می‌شود و نیاز به بهبود دارد (به توضیحات بالا مراجعه شود).</item>
    /// </list>
    /// </remarks>
    public async Task<Result<List<ProductListItemDto>>> Handle(
        GetProductListQuery request,
        CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: بارگذاری و JOIN کالاها با دسته‌بندی‌ها
        // ================================================================
        // ⚠️ توجه: Global Query Filter به‌صورت خودکار TenantId را روی هر دو
        // جدول (Products و ProductCategories) اعمال می‌کند.
        // بنابراین این کوئری فقط کالاها و دسته‌بندی‌های شرکت جاری را بازمی‌گرداند.
        var products = await dbContext.Products
            .AsNoTracking()
            // مرتب‌سازی بر اساس نام کالا (به‌صورت صعودی)
            .OrderBy(p => p.Name)
            // JOIN با ProductCategories برای دریافت نام دسته‌بندی
            // ⚠️ توجه: اگر کالایی بدون دسته‌بندی ثبت شده باشد، در خروجی ظاهر نمی‌شود.
            // این رفتار ممکن است نیاز به بازبینی داشته باشد (استفاده از Left Join به‌جای Inner Join)
            .Join(
                dbContext.ProductCategories,
                p => p.CategoryId,
                c => c.Id,
                (p, c) => new ProductListItemDto(
                    p.Id,
                    p.Sku,
                    p.Name,
                    c.Name,  // نام دسته‌بندی
                    p.IsActive))
            .ToListAsync(cancellationToken);

        // ================================================================
        // مرحله ۲: بازگرداندن لیست کالاها (حتی اگر خالی باشد)
        // ================================================================
        return Result<List<ProductListItemDto>>.Success(products);
    }
}