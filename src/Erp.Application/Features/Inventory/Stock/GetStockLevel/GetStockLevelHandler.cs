using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Application.Features.Inventory.Common.Interfaces;
using MediatR;

namespace Erp.Application.Features.Inventory.Stock.GetStockLevel;

/// <summary>
/// پردازشگر <see cref="GetStockLevelQuery"/> — محاسبه‌ی موجودی لحظه‌ای یک
/// کالا در یک انبار از جمع <c>StockMovement.SignedQuantity</c>.
/// </summary>
/// <remarks>
/// <para><b>کارکرد:</b> ابتدا دسترسی خواندن کاربر به انبار هدف بررسی می‌شود
/// (طبق سند ۲، بخش ۷.۵)، سپس محاسبه‌ی موجودی از
/// <see cref="IStockLevelQueryService"/> گرفته می‌شود.</para>
/// <para><b>Edge Case:</b> نبود هیچ تراکنشی برای ترکیب (کالا، انبار) به
/// معنای موجودی صفر است.</para>
/// </remarks>
public sealed class GetStockLevelHandler(
    IResourceAccessChecker resourceAccessChecker,
    IStockLevelQueryService stockLevelQueryService)
    : IRequestHandler<GetStockLevelQuery, Result<decimal>>
{
    /// <param name="request">شناسه‌ی کالا و انبار مورد پرس‌وجو.</param>
    /// <param name="cancellationToken">توکن لغو.</param>
    /// <returns>
    /// <see cref="Result{T}.Success"/> با موجودی خالص؛ یا
    /// <see cref="Result{T}.Failure"/> در صورت نبود دسترسی به انبار.
    /// </returns>
    public async Task<Result<decimal>> Handle(
        GetStockLevelQuery request,
        CancellationToken cancellationToken)
    {
        var hasAccess = await resourceAccessChecker.HasAccessAsync(
            ResourceType.Warehouse,
            request.WarehouseId,
            requireWriteAccess: false,
            cancellationToken);

        if (!hasAccess)
            return Result<decimal>.Failure("شما به این انبار دسترسی ندارید.");

        var balance = await stockLevelQueryService.GetCurrentStockAsync(
            request.ProductId,
            request.WarehouseId,
            cancellationToken);

        return Result<decimal>.Success(balance);
    }
}