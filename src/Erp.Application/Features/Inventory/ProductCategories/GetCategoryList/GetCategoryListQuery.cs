using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.ProductCategories.GetCategoryList;

/// <summary>
/// درخواست (Query) برای دریافت لیست دسته‌بندی‌های کالاهای شرکت جاری.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۱ (ایجاد کالا) و بخش ۳ (دسته‌بندی کالاها):</b></para>
/// <para><b>سناریوی استفاده:</b></para>
/// این Query زمانی استفاده می‌شود که کاربر در فرم ایجاد یا ویرایش کالا،
/// نیاز به انتخاب دسته‌بندی از یک Dropdown/ComboBox دارد. لیست دسته‌بندی‌ها
/// به‌صورت فلت (Flat) بازگردانده می‌شود و شامل شناسه، نام و شناسهٔ والد است.
/// <para/>
/// <b>چرا ساختار درختی (Tree) در اینجا پیاده‌سازی نشده است؟</b>
/// برای پر کردن یک Dropdown ساده، ساختار فلت (مسطح) کافی است و نیازی به
/// بازسازی ساختار درختی در سمت کلاینت نیست. در صورت نیاز به نمایش ساختار
/// سلسله‌مراتبی (مثلاً با تورفتگی)، این کار می‌تواند در لایهٔ Presentation
/// (Blazor) با استفاده از <c>ParentCategoryId</c> انجام شود.
/// <para/>
/// <b>دسترسی و امنیت (مطابق با سند ۲، بخش ۷):</b>
/// دسته‌بندی‌های کالا (<see cref="ProductCategory"/>) موجودیت‌های سطح Tenant
/// هستند و همهٔ کاربران با مجوز <c>Product_View</c> یا <c>Category_Manage</c>
/// می‌توانند لیست آن‌ها را مشاهده کنند. نیازی به <see cref="IResourceAccessChecker"/>
/// نیست زیرا دسته‌بندی‌ها به یک منبع خاص (مثل Warehouse) محدود نمی‌شوند.
/// </remarks>
public sealed record GetCategoryListQuery : IRequest<Result<List<CategoryOptionDto>>>;

/// <summary>
/// نمای خلاصه (Summary View) از یک دسته‌بندی برای استفاده در Dropdown/ComboBox.
/// </summary>
/// <param name="Id">شناسهٔ یکتای دسته‌بندی.</param>
/// <param name="Name">نام دسته‌بندی — برای نمایش به کاربر.</param>
/// <param name="ParentCategoryId">شناسهٔ دسته‌بندی والد (در صورت وجود) — برای ساختار درختی.</param>
/// <remarks>
/// <para><b>چرا فقط این فیلدها انتخاب شده‌اند؟</b></para>
/// <list type="bullet">
/// <item><b>Id:</b> برای ارجاع به دسته‌بندی در عملیات‌های بعدی (ایجاد/ویرایش کالا).</item>
/// <item><b>Name:</b> نام دسته‌بندی برای نمایش به کاربر در Dropdown.</item>
/// <item><b>ParentCategoryId:</b> برای امکان بازسازی ساختار درختی در سمت کلاینت
/// (در صورت نیاز به نمایش سلسله‌مراتبی با تورفتگی).</item>
/// </list>
/// <para/>
/// <b>سناریوهای استفاده از DTO:</b>
/// <list type="bullet">
/// <item><b>Dropdown انتخاب دسته‌بندی:</b> در فرم ایجاد/ویرایش کالا.</item>
/// <item><b>فیلتر بر اساس دسته‌بندی:</b> در صفحهٔ لیست کالاها برای فیلتر کردن نتایج.</item>
/// <item><b>گزارش‌گیری:</b> به‌عنوان منبع داده برای گزارش‌های گروه‌بندی‌شده بر اساس دسته‌بندی.</item>
/// </list>
/// </remarks>
public sealed record CategoryOptionDto(
    Guid Id,
    string Name,
    Guid? ParentCategoryId);

