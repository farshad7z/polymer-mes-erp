using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.UnitsOfMeasure.CreateUnitOfMeasure;


/// <summary>
/// Handler مربوط به <see cref="CreateUnitOfMeasureCommand"/> — مسئول ایجاد واحد اندازه‌گیری جدید.
/// </summary>
/// <remarks>
/// <para><b>جریان اجرا (Flow):</b></para>
/// <list type="number">
/// <item>دریافت <see cref="TenantId"/> جاری از <see cref="ITenantProvider"/>.</item>
/// <item>ساخت یک <see cref="UnitOfMeasure"/> جدید با استفاده از متد Factory <see cref="UnitOfMeasure.CreateForTenant"/>.</item>
/// <item>افزودن به DbContext و ذخیره‌سازی در دیتابیس.</item>
/// <item>بازگرداندن شناسه و نام واحد جدید به‌عنوان پاسخ.</item>
/// </list>
/// <para/>
/// <b>نکته‌ی معماری (مطابق با سند ۳، بخش ۳):</b>
/// واحدهای اندازه‌گیری می‌توانند سراسری (Global) یا اختصاصی هر شرکت (Tenant-specific) باشند.
/// این Endpoint صرفاً برای ایجاد واحدهای اختصاصی طراحی شده است. واحدهای سراسری فقط از طریق
/// Seeder اولیه (در زمان راه‌اندازی سیستم) ایجاد می‌شوند و هیچ کاربری (حتی ادمین) نمی‌تواند
/// آن‌ها را ایجاد یا حذف کند.
/// <para/>
/// <b>Gap شناسایی‌شده (نیاز به اصلاح):</b>
/// در پیاده‌سازی فعلی، یکتایی (Unique) نام واحد در سطح Tenant بررسی نمی‌شود.
/// طبق سند ۳، نام واحد باید در بین واحدهای سراسری و واحدهای همان شرکت یکتا باشد.
/// این بررسی باید با یک کوئری به دیتابیس قبل از ایجاد، انجام شود.
/// </remarks>
public sealed class CreateUnitOfMeasureHandler(
    IApplicationDbContext dbContext,
    ITenantProvider tenantProvider
) : IRequestHandler<CreateUnitOfMeasureCommand, Result<CreateUnitOfMeasureResponse>>
{
    /// <summary>
    /// پردازش درخواست ایجاد واحد اندازه‌گیری جدید.
    /// </summary>
    /// <param name="request">داده‌های واحد جدید (نام، نماد، نوع).</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result{T}.Success"/> با <see cref="CreateUnitOfMeasureResponse"/> شامل Id و Name.
    /// در صورت شکست: <see cref="Result{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    /// <remarks>
    /// <para><b>سناریوهای موفق:</b></para>
    /// <list type="bullet">
    /// <item>یک شرکت می‌خواهد واحد «کارتن ۲۴تایی» را برای محصولات بسته‌بندی خود تعریف کند.</item>
    /// <item>یک شرکت می‌خواهد واحد «پالت» را برای حمل‌ونقل کالاهای سنگین تعریف کند.</item>
    /// </list>
    /// <para/>
    /// <b>سناریوهای خطا (که باید در آینده پوشش داده شوند):</b>
    /// <list type="bullet">
    /// <item>نام واحد قبلاً در این شرکت ثبت شده است → باید خطای «DuplicateName» برگرداند.</item>
    /// <item>نام یا نماد خالی است → <see cref="ArgumentException"/> در لایه Domain پرتاب می‌شود.</item>
    /// <item>نوع واحد نامعتبر است → در لایه Domain بررسی می‌شود.</item>
    /// </list>
    /// </remarks>
    public async Task<Result<CreateUnitOfMeasureResponse>> Handle(
        CreateUnitOfMeasureCommand request,
        CancellationToken cancellationToken)
    {
        // دریافت شناسه‌ی شرکت جاری از Context (از طریق ITenantProvider)
        // طبق سند ۳، بخش ۳: هر واحد اختصاصی باید به یک Tenant تعلق داشته باشد
        var tenantId = tenantProvider.GetCurrentTenantId();

        // ================================================================
        // ⚠️ Gap معماری (نیاز به اصلاح قبل از انتشار):
        // در اینجا باید یک اعتبارسنجی برای یکتایی نام واحد در سطح Tenant اضافه شود.
        // طبق سند ۳، نام واحد باید در بین واحدهای سراسری (TenantId=null)
        // و واحدهای همان شرکت یکتا باشد.
        // 
        var exists = await dbContext.UnitsOfMeasure
            .AnyAsync(u => u.TenantId == null || u.TenantId == tenantId
                        && u.Name == request.Name, cancellationToken);
         if (exists) return Result<CreateUnitOfMeasureResponse>.Failure("نام واحد تکراری است.");
        // ================================================================

        // ساخت واحد اندازه‌گیری جدید با استفاده از Factory Method
        // این متد اعتبارسنجی‌های اولیه (نام و نماد خالی نباشند) را انجام می‌دهد
        // و TenantId را به‌عنوان مقداردار به موجودیت نسبت می‌دهد
        var unit = UnitOfMeasure.CreateForTenant(
            tenantId,
            request.Name,
            request.Symbol,
            request.UnitType);

        // افزودن به DbContext (موجودیت در حالت Added قرار می‌گیرد)
        dbContext.UnitsOfMeasure.Add(unit);

        // ذخیره‌سازی در دیتابیس (INSERT در جدول inventory."UnitsOfMeasure")
        await dbContext.SaveChangesAsync(cancellationToken);

        // بازگرداندن پاسخ موفقیت‌آمیز شامل شناسه و نام واحد جدید
        return Result<CreateUnitOfMeasureResponse>.Success(
            new CreateUnitOfMeasureResponse(unit.Id, unit.Name));
    }
}