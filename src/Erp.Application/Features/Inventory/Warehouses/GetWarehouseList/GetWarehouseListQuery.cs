using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Inventory.Warehouses.GetWarehouseList;

/// <summary>
/// درخواست (Query) برای دریافت لیست انبارهایی که کاربر جاری به آن‌ها دسترسی دارد.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۵ (مشاهده انبارها) و سند ۲، بخش ۷.۴ (دسترسی سطح منبع):</b></para>
/// <para><b>سناریوی اصلی (طبق سند ۳، بخش ۷.۵):</b></para>
/// «سارا لیست انبارها را می‌بیند → فقط انبارهای مجاز»
/// <para/>
/// این Query قلب ماژول مدیریت دسترسی به انبارها است. برخلاف <see cref="GetProductListQuery"/>
/// که در آن <see cref="Product"/> یک Entity سطح Tenant است و نیاز به بررسی دسترسی
/// سطح منبع ندارد، <see cref="Warehouse"/> یک منبع <b>Scoped</b> محسوب می‌شود.
/// به این معنا که هر کاربر فقط به انبارهایی دسترسی دارد که به‌صورت صریح به او
/// اعطا شده است (از طریق <see cref="UserWarehouseAccess"/>).
/// <para/>
/// <b>تفاوت کلیدی با GetProductListQuery:</b>
/// <list type="bullet">
/// <item><b>GetProductListQuery:</b> نیازی به <see cref="IResourceAccessChecker"/> ندارد
/// زیرا Product یک Entity سطح Tenant است و همهٔ کاربران با مجوز <c>Product_View</c>
/// می‌توانند همهٔ کالاها را ببینند.</item>
/// <item><b>GetWarehouseListQuery:</b> نیازمند <see cref="IResourceAccessChecker"/> است
/// زیرا Warehouse یک منبع Scoped است و هر کاربر فقط انبارهای مجاز خود را می‌بیند.</item>
/// </list>
/// <para/>
/// <b>دسترسی و امنیت (طبق سند ۲، بخش ۷.۴ و ۷.۵):</b>
/// <list type="bullet">
/// <item>کاربر باید مجوز <c>Inventory.Warehouse.Manage</c> یا <c>Inventory.Product.View</c>
/// (یا هر مجوز دیگری که نیاز به مشاهدهٔ انبار دارد) داشته باشد.</item>
/// <item>صرفاً داشتن مجوز کافی نیست؛ کاربر باید از طریق <see cref="UserWarehouseAccess"/>
/// به انبار خاص دسترسی داشته باشد.</item>
/// <item>این Query با <see cref="IResourceAccessChecker"/> بررسی می‌کند که کاربر
/// به کدام انبارها دسترسی دارد و فقط همان‌ها را بازمی‌گرداند.</item>
/// </list>
/// <para/>
/// <b>سناریوهای استفاده:</b>
/// <list type="bullet">
/// <item><b>صفحهٔ اصلی انبار:</b> نمایش لیست انبارهای قابل‌دسترس برای کاربر در داشبورد.</item>
/// <item><b>فرم‌های انتخاب انبار:</b> پر کردن Dropdown/ComboBox در فرم‌های ثبت تراکنش
/// (ورود/خروج/انتقال) با انبارهای مجاز کاربر.</item>
/// <item><b>گزارش‌گیری:</b> نمایش گزارش‌های موجودی فقط برای انبارهای قابل‌دسترس.</item>
/// <item><b>مدیریت دسترسی:</b> به‌عنوان منبع داده برای پنل مدیریت دسترسی کاربران به انبارها.</item>
/// </list>
/// <para/>
/// <b>Edge Cases پوشش‌داده‌شده:</b>
/// <list type="bullet">
/// <item><b>کاربر بدون دسترسی به هیچ انباری:</b> لیست خالی بازگردانده می‌شود (نه خطا).</item>
/// <item><b>کاربر با نقش ادمین (Admin):</b> معمولاً همهٔ انبارها را می‌بیند (دسترسی کامل).</item>
/// <item><b>انبارهای غیرفعال (IsActive = false):</b> در لیست نمایش داده نمی‌شوند (طبق سند ۳).</item>
/// <item><b>Tenant Isolation:</b> Global Query Filter به‌صورت خودکار TenantId را اعمال می‌کند.</item>
/// </list>
/// <para/>
/// <b>نکتهٔ معماری (محدودیت فعلی و توصیه برای بهبود):</b>
/// این Query در حال حاضر فاقد پارامترهای <b>صفحه‌بندی (Pagination)</b> و <b>فیلتر (Filtering)</b> است.
/// در صورت افزایش تعداد انبارها (بیش از ۱۰۰ انبار در یک Tenant)، پیشنهاد می‌شود:
/// <list type="bullet">
/// <item><b>PageNumber / PageSize:</b> برای صفحه‌بندی و کاهش حجم پاسخ.</item>
/// <item><b>SearchTerm:</b> جستجوی متن آزاد در Name و Code.</item>
/// <item><b>IsActive:</b> فیلتر بر اساس وضعیت فعال/غیرفعال.</item>
/// </list>
/// </remarks>
public sealed record GetWarehouseListQuery : IRequest<Result<List<WarehouseListItemDto>>>;

/// <summary>
/// نمای خلاصه (Summary View) از یک انبار برای نمایش در لیست.
/// </summary>
/// <param name="Id">شناسهٔ یکتای انبار.</param>
/// <param name="Name">نام انبار — برای نمایش به کاربر.</param>
/// <param name="Code">کد کوتاه انبار — یکتا در سطح Tenant، برای مکاتبات و انتخاب سریع.</param>
/// <param name="IsDefault">نشان‌دهندهٔ این‌که آیا این انبار، انبار پیش‌فرض شرکت است یا خیر.</param>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۳ (موجودیت Warehouse) و سند ۲، بخش ۷.۵ (دسترسی سطح منبع):</b></para>
/// <para><b>چرا فقط این فیلدها انتخاب شده‌اند؟</b></para>
/// <list type="bullet">
/// <item><b>Id:</b> برای ارجاع به انبار در عملیات‌های بعدی (ثبت تراکنش، مدیریت دسترسی، ...).</item>
/// <item><b>Name:</b> نام انبار برای نمایش به کاربر در لیست‌ها و Dropdownها.</item>
/// <item><b>Code:</b> کد کوتاه برای انتخاب سریع در فرم‌ها و مکاتبات.</item>
/// <item><b>IsDefault:</b> برای تشخیص انبار پیش‌فرض و پیش‌انتخاب آن در فرم‌های جدید.</item>
/// </list>
/// <para/>
/// <b>فیلدهای حذف‌شده از نمای لیست (برای کاهش حجم پاسخ):</b>
/// <list type="bullet">
/// <item><b>Address:</b> آدرس کامل — فقط در صفحهٔ جزئیات انبار نمایش داده می‌شود.</item>
/// <item><b>IsActive:</b> وضعیت فعال/غیرفعال — معمولاً در لیست، فقط انبارهای فعال نمایش داده می‌شوند.</item>
/// </list>
/// <para/>
/// <b>سناریوهای استفاده از DTO:</b>
/// <list type="bullet">
/// <item><b>لیست انبارها در UI:</b> نمایش در جدول با ستون‌های Code، Name و Default.</item>
/// <item><b>انتخاب انبار در فرم‌ها:</b> استفاده در Dropdown/ComboBox با نمایش Name و Code.</item>
/// <item><b>گزارش‌گیری:</b> به‌عنوان منبع داده برای گزارش‌های موجودی و عملکرد انبارها.</item>
/// <item><b>مدیریت دسترسی:</b> به‌عنوان لیست منابع قابل‌دسترس برای اعطا/لغو دسترسی به کاربران.</item>
/// </list>
/// <para/>
/// <b>نکتهٔ امنیتی (مطابق با سند ۲، بخش ۷.۴):</b>
/// این DTO فقط اطلاعات عمومی انبار را افشا می‌کند. اطلاعات حساس مانند آدرس کامل
/// یا جزئیات تماس در این سطح نمایش داده نمی‌شوند و باید در صفحهٔ جزئیات با مجوز
/// بالاتر (مثلاً <c>Warehouse_Manage</c>) قابل‌مشاهده باشند.
/// </remarks>
public sealed record WarehouseListItemDto(
    Guid Id,
    string Name,
    string Code,
    bool IsDefault);