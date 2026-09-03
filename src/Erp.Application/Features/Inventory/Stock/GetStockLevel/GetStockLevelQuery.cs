using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Inventory.Stock.GetStockLevel;

/// <summary>
/// درخواست (Query) برای دریافت موجودی لحظه‌ای (Stock Level) یک کالا در یک انبار مشخص.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۴ (مشاهده موجودی) و سند ۲، بخش ۷.۵ (دسترسی سطح منبع):</b></para>
/// <para><b>سناریوی استفاده:</b></para>
/// این Query زمانی استفاده می‌شود که کاربر نیاز دارد موجودی فعلی یک کالا را در یک انبار خاص
/// مشاهده کند. این اطلاعات برای تصمیم‌گیری در مورد ثبت سفارش جدید، انتقال موجودی،
/// یا تأیید موجودی کافی قبل از انجام عملیات حیاتی است.
/// <para/>
/// <b>دسترسی و امنیت (طبق سند ۲، بخش ۷.۵):</b>
/// اگرچه این یک Query (خواندن) است، اما طبق قانون ثابت پروژه، هر Query/Command که روی
/// یک منبع <c>Scoped</c> (مانند Warehouse) کار می‌کند، موظف است از
/// <see cref="IResourceAccessChecker"/> برای تأیید دسترسی کاربر استفاده کند.
/// در اینجا <c>requireWriteAccess = false</c> است زیرا عملیات فقط خواندنی است.
/// </remarks>
public sealed record GetStockLevelQuery(
    Guid ProductId,
    Guid WarehouseId
) : IRequest<Result<decimal>>;
