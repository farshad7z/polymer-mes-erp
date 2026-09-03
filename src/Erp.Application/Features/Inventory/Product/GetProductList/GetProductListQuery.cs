using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Inventory.Products.GetProductList;

/// <summary>
/// درخواست (Query) برای دریافت لیست کالاها با اطلاعات پایه.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۴ (مشاهده کالاها):</b></para>
/// <para><b>سناریوی استفاده:</b></para>
/// این Query زمانی استفاده می‌شود که کاربر نیاز دارد لیست کالاهای موجود در سیستم را
/// با اطلاعات پایه (شناسه، کد، نام، نام دسته‌بندی و وضعیت فعال/غیرفعال) مشاهده کند.
/// کاربردهای معمول:
/// <list type="bullet">
/// <item>نمایش لیست کالاها در صفحهٔ اصلی ماژول انبار</item>
/// <item>پر کردن Dropdown/ComboBox برای انتخاب کالا در فرم‌های مختلف (ثبت سفارش، تنظیم موجودی، ...)</item>
/// <item>استفاده در گزارش‌های مدیریتی برای نمایش وضعیت کلی کالاها</item>
/// <item>صادرات لیست کالاها به Excel/CSV برای تحلیل‌های خارج از سیستم</item>
/// </list>
/// <para/>
/// <b>نکتهٔ معماری (محدودیت فعلی):</b>
/// در حال حاضر این Query فاقد پارامترهای <b>صفحه‌بندی (Pagination)</b>، <b>فیلتر (Filtering)</b>
/// و <b>مرتب‌سازی (Sorting)</b> است. این بدان معناست که در صورت افزایش تعداد کالاها
/// (بیش از چند هزار رکورد)، عملکرد (Performance) به‌شدت کاهش می‌یابد و بار اضافی
/// بر روی سرور و شبکه تحمیل می‌شود.
/// <para/>
/// <b>توصیه برای بهبود در آینده:</b>
/// برای مقیاس‌پذیری بهتر، پیشنهاد می‌شود پارامترهای زیر به این Query اضافه شوند:
/// <list type="bullet">
/// <item><b>PageNumber / PageSize:</b> برای صفحه‌بندی و کاهش حجم پاسخ</item>
/// <item><b>SearchTerm:</b> جستجوی متن آزاد در Sku، Name و Barcode</item>
/// <item><b>CategoryId:</b> فیلتر بر اساس دسته‌بندی</item>
/// <item><b>IsActive:</b> فیلتر بر اساس وضعیت فعال/غیرفعال</item>
/// <item><b>SortBy / SortDirection:</b> مرتب‌سازی بر اساس Sku، Name، Category و ...</item>
/// </list>
/// <para/>
/// <b>دسترسی و امنیت (مطابق با <see cref="Permissions.Inventory.Product_View"/>):</b>
/// این Query نیازمند مجوز <c>Inventory.Product.View</c> است و کاربر باید به‌طور کلی
/// مجوز مشاهدهٔ کالاها را داشته باشد (دسترسی سطح منبع (Resource Access) در اینجا
/// اعمال نمی‌شود زیرا این Query به یک انبار خاص محدود نیست).
/// </remarks>
public sealed record GetProductListQuery : IRequest<Result<List<ProductListItemDto>>>;

/// <summary>
/// نمای خلاصه (Summary View) از یک کالا برای نمایش در لیست.
/// </summary>
/// <param name="Id">شناسهٔ یکتای کالا.</param>
/// <param name="Sku">کد کالا — یکتا در سطح Tenant.</param>
/// <param name="Name">نام کالا.</param>
/// <param name="CategoryName">نام دسته‌بندی کالا (برای نمایش به کاربر).</param>
/// <param name="IsActive">وضعیت فعال/غیرفعال بودن کالا.</param>
/// <remarks>
/// <para><b>چرا فقط این فیلدها انتخاب شده‌اند؟</b></para>
/// <list type="bullet">
/// <item><b>Id:</b> برای ارجاع به کالا در عملیات‌های بعدی (ویرایش، حذف، مشاهدهٔ جزئیات).</item>
/// <item><b>Sku:</b> کد انسان‌خوان که در مکاتبات، گزارش‌ها و بارکد استفاده می‌شود.</item>
/// <item><b>Name:</b> نام کالا برای نمایش به کاربر.</item>
/// <item><b>CategoryName:</b> دسته‌بندی برای گروه‌بندی و جستجوی بهتر.</item>
/// <item><b>IsActive:</b> برای امکان فیلتر و تشخیص کالاهای غیرفعال (متروک).</item>
/// </list>
/// <para/>
/// <b>فیلدهای حذف‌شده از نمای لیست (برای کاهش حجم پاسخ):</b>
/// <list type="bullet">
/// <item><b>Description:</b> توضیحات کامل — فقط در صفحهٔ جزئیات نمایش داده می‌شود.</item>
/// <item><b>Barcode:</b> بارکد — فقط در صفحهٔ جزئیات یا برای اسکنرهای دستی لازم است.</item>
/// <item><b>CategoryId:</b> شناسهٔ دسته‌بندی — نیازی به نمایش در لیست نیست.</item>
/// <item><b>BaseUnitOfMeasureId:</b> شناسهٔ واحد پایه — نیازی به نمایش در لیست نیست.</item>
/// <item><b>CostPriceAmount / CurrencyCode:</b> قیمت خرید — اطلاعات حساس مالی که در لیست عمومی نمایش داده نمی‌شود.</item>
/// <item><b>MinimumStockLevel:</b> حداقل موجودی — فقط در صفحهٔ جزئیات یا گزارش‌های تخصصی.</item>
/// </list>
/// <para/>
/// <b>سناریوهای استفاده از DTO:</b>
/// <list type="bullet">
/// <item><b>لیست کالاها در UI:</b> نمایش در جدول با ستون‌های Sku، Name، Category و Active.</item>
/// <item><b>انتخاب کالا در فرم‌ها:</b> استفاده در Dropdown/ComboBox با نمایش Name و Sku.</item>
/// <item><b>گزارش‌گیری:</b> به‌عنوان منبع داده برای گزارش‌های مدیریتی.</item>
/// <item><b>API پاسخ:</b> به‌عنوان پاسخ استاندارد برای Endpointهای لیست کالاها.</item>
/// </list>
/// </remarks>
public sealed record ProductListItemDto(
    Guid Id,
    string Sku,
    string Name,
    string CategoryName,
    bool IsActive);