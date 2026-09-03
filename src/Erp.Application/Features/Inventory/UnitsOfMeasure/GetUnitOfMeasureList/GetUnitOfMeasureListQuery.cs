using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Inventory.UnitsOfMeasure.GetUnitOfMeasureList;

/// <summary>
/// درخواست (Query) برای دریافت لیست واحدهای اندازه‌گیری شرکت جاری (به‌همراه واحدهای سراسری).
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۳ (واحدهای اندازه‌گیری) و بخش ۷.۱ (ایجاد کالا):</b></para>
/// <para><b>سناریوی استفاده:</b></para>
/// این Query زمانی استفاده می‌شود که کاربر در فرم ایجاد یا ویرایش کالا،
/// نیاز به انتخاب واحد پایه (BaseUnitOfMeasure) از یک Dropdown/ComboBox دارد.
/// لیست واحدها شامل دو نوع واحد است:
/// <list type="bullet">
/// <item><b>واحدهای سراسری (Global):</b> مانند «کیلوگرم»، «متر»، «عدد» —
/// که <c>TenantId = null</c> دارند و برای همهٔ شرکت‌ها قابل‌استفاده هستند.</item>
/// <item><b>واحدهای اختصاصی (Tenant-specific):</b> مانند «کارتن ۲۴تایی» —
/// که <c>TenantId = CurrentTenantId</c> دارند و فقط برای همان شرکت معنا دارند.</item>
/// </list>
/// <para/>
/// <b>چرا هر دو نوع واحد در یک لیست بازگردانده می‌شوند؟</b>
/// طبق سند ۳، بخش ۳، یک شرکت می‌تواند هم از واحدهای سراسری (مثل کیلوگرم)
/// و هم از واحدهای اختصاصی خودش (مثل کارتن ۲۴تایی) استفاده کند. این Query
/// هر دو را در یک لیست ترکیبی بازمی‌گرداند تا کاربر بتواند از بین همهٔ
/// گزینه‌های معتبر انتخاب کند.
/// <para/>
/// <b>تفاوت با Queryهای دیگر (مانند GetCategoryListQuery):</b>
/// <list type="bullet">
/// <item><see cref="GetCategoryListQuery"/>: فقط دسته‌بندی‌های شرکت جاری را
/// بازمی‌گرداند (زیرا دسته‌بندی‌ها همیشه اختصاصی هر شرکت هستند).</item>
/// <item><see cref="GetUnitOfMeasureListQuery"/>: هم واحدهای سراسری و هم
/// اختصاصی را بازمی‌گرداند (زیرا واحدها می‌توانند سراسری باشند).</item>
/// </list>
/// <para/>
/// <b>دسترسی و امنیت:</b>
/// واحدهای اندازه‌گیری (<see cref="UnitOfMeasure"/>) موجودیت‌های سطح Tenant
/// با قابلیت سراسری هستند. همهٔ کاربران با مجوز <c>Product_View</c> یا
/// <c>UnitOfMeasure_Manage</c> می‌توانند لیست واحدها را مشاهده کنند.
/// نیازی به <see cref="IResourceAccessChecker"/> نیست زیرا واحدها به یک
/// منبع خاص (مثل Warehouse) محدود نمی‌شوند.
/// </remarks>
public sealed record GetUnitOfMeasureListQuery : IRequest<Result<List<UnitOfMeasureOptionDto>>>;

/// <summary>
/// نمای خلاصه (Summary View) از یک واحد اندازه‌گیری برای استفاده در Dropdown/ComboBox.
/// </summary>
/// <param name="Id">شناسهٔ یکتای واحد اندازه‌گیری.</param>
/// <param name="Name">نام نمایشی واحد (مثلاً «کیلوگرم» یا «کارتن ۲۴تایی») — برای نمایش به کاربر.</param>
/// <param name="Symbol">نماد کوتاه واحد (مثلاً «kg» یا «CTN») — برای نمایش فشرده در کنار نام.</param>
/// <remarks>
/// <para><b>چرا فقط این فیلدها انتخاب شده‌اند؟</b></para>
/// <list type="bullet">
/// <item><b>Id:</b> برای ارجاع به واحد در عملیات‌های بعدی (ایجاد/ویرایش کالا، قیمت‌گذاری و ...).</item>
/// <item><b>Name:</b> نام کامل واحد برای نمایش به کاربر در Dropdown.</item>
/// <item><b>Symbol:</b> نماد کوتاه برای نمایش فشرده (مثلاً در کنار عدد موجودی).</item>
/// </list>
/// <para/>
/// <b>فیلدهای حذف‌شده از نمای لیست (برای کاهش حجم پاسخ):</b>
/// <list type="bullet">
/// <item><b>TenantId:</b> در Dropdown نیازی به نمایش نیست (کاربر فقط نام/نماد را می‌بیند).</item>
/// <item><b>UnitType:</b> نوع واحد (Weight, Volume, Count, Length) — این فیلد در Dropdown
/// انتخاب واحد پایه نیازی نیست، اما در اعتبارسنجی تبدیل واحد (ProductUnitConversion)
/// در Backend استفاده می‌شود.</item>
/// </list>
/// <para/>
/// <b>سناریوهای استفاده از DTO:</b>
/// <list type="bullet">
/// <item><b>Dropdown انتخاب واحد پایه:</b> در فرم ایجاد/ویرایش کالا.</item>
/// <item><b>Dropdown انتخاب واحد در تبدیل واحد:</b> در فرم ایجاد ProductUnitConversion.</item>
/// <item><b>نمایش واحد در لیست کالاها:</b> به‌عنوان ستون اضافی برای نمایش واحد پایه.</item>
/// <item><b>گزارش‌گیری:</b> به‌عنوان منبع داده برای گزارش‌های گروه‌بندی‌شده بر اساس واحد.</item>
/// </list>
/// <para/>
/// <b>نکتهٔ معماری (TenantId در UnitOfMeasure):</b>
/// واحدهای اندازه‌گیری با <c>TenantId = null</c> (سراسری) و <c>TenantId = CurrentTenantId</c>
/// (اختصاصی) در یک لیست ترکیبی بازگردانده می‌شوند. این طراحی به شرکت‌ها اجازه
/// می‌دهد از واحدهای استاندارد جهانی به‌همراه واحدهای سفارشی خود استفاده کنند.
/// </remarks>
public sealed record UnitOfMeasureOptionDto(
    Guid Id,
    string Name,
    string Symbol);
    