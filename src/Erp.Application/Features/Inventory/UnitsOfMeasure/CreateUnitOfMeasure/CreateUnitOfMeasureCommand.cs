using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Inventory;
using MediatR;

namespace Erp.Application.Features.Inventory.UnitsOfMeasure.CreateUnitOfMeasure;


/// <summary>
/// درخواست ایجاد یک واحد اندازه‌گیری جدید برای شرکت جاری.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۳ (واحدهای اندازه‌گیری):</b></para>
/// این Command برای ایجاد واحدهای اختصاصی هر شرکت (مانند «کارتن ۲۴تایی») استفاده می‌شود.
/// واحدهای سراسری (مثل «کیلوگرم») فقط از طریق Seed اولیه سیستم ایجاد می‌شوند و کاربران
/// عادی نمی‌توانند آن‌ها را بسازند.
/// <para/>
/// <b>اعتبارسنجی:</b>
/// <list type="bullet">
/// <item>نام واحد (Name) نباید خالی باشد (در <see cref="UnitOfMeasure.CreateForTenant"/> بررسی می‌شود).</item>
/// <item>نماد (Symbol) نباید خالی باشد.</item>
/// <item>نوع واحد (UnitType) باید یکی از مقادیر معتبر باشد.</item>
/// <item>یکتایی نام در سطح Tenant در Handler (با کوئری روی دیتابیس) باید بررسی شود — 
/// این مورد در پیاده‌سازی فعلی وجود ندارد و نیاز به تکمیل دارد.</item>
/// </list>
/// </remarks>
public sealed record CreateUnitOfMeasureCommand(
    string Name,
    string Symbol,
    UnitType UnitType
) : IRequest<Result<CreateUnitOfMeasureResponse>>;

/// <summary>
/// پاسخ موفقیت‌آمیز ایجاد واحد اندازه‌گیری.
/// </summary>
public sealed record CreateUnitOfMeasureResponse(Guid Id, string Name);
