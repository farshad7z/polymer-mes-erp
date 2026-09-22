
namespace Erp.Application.Features.Inventory.Common.Interfaces;

/// <summary>
/// مسئول محاسبه‌ی موجودی فعلی یک کالا در یک انبار.
/// </summary>
/// <remarks>
/// <para><b>⚠️ چرا این Interface الان Extract شد (طبق قانون پروژه):</b></para>
/// <para>
/// در Architecture-Deviations-Log قانونی داریم: «انتزاع فقط بعد از
/// حداقل ۳ تکرار واقعی». تا قبل از اضافه‌شدن ReverseTransferCommand،
/// منطق <c>SumAsync(m => m.SignedQuantity)</c> در ۲-۳ Handler تکرار شده
/// بود — که هنوز زیر آستانه بود.
/// </para>
/// <para>
/// با اضافه‌شدن ReverseTransferHandler، این تکرار به ۴ نمونه‌ی مستقل رسید:
/// <list type="number">
/// <item>AdjustStockHandler — برای بررسی کفایت موجودی در کاهش.</item>
/// <item>TransferStockHandler — برای بررسی کفایت موجودی در مبدأ.</item>
/// <item>ReverseStockMovementHandler — برای بررسی کفایت موجودی در Reversal.</item>
/// <item>ReverseTransferHandler — برای بررسی کفایت موجودی در مقصد.</item>
/// </list>
/// به‌علاوه، GetStockLevelHandler هم همین منطق را دارد (مجموع ۵ نقطه).
/// </para>
///
/// <para><b>⚠️ چرا Interface (نه Extension Method):</b></para>
/// <list type="bullet">
/// <item><b>الگوی پروژه:</b> همه‌ی سرویس‌های Application از طریق
/// Interface تعریف و در Erp.Infrastructure پیاده می‌شوند.</item>
/// <item><b>Testability:</b> در تست‌های Unit به‌سادگی Mock می‌شود.</item>
/// <item><b>SRP:</b> منطق محاسبه‌ی موجودی یک مفهوم مستقل است.</item>
/// </list>
/// </remarks>
public interface IStockLevelQueryService
{
    /// <summary>
    /// دریافت موجودی فعلی یک کالا در یک انبار مشخص.
    /// </summary>
    /// <param name="productId">شناسه‌ی کالا.</param>
    /// <param name="warehouseId">شناسه‌ی انبار.</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <returns>موجودی فعلی به‌صورت decimal.</returns>
    /// <remarks>
    /// این متد از Global Query Filter رد می‌شود — یعنی شرط
    /// <c>TenantId</c> و <c>IsDeleted</c> به‌طور خودکار اعمال می‌شود.
    /// </remarks>
    Task<decimal> GetCurrentStockAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken = default);
}