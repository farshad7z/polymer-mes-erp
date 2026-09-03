using Erp.Domain.Common;

namespace Erp.Domain.Entities.Inventory;

/// <summary>
/// دسترسی یک کاربر مشخص به یک انبار مشخص — پیاده‌سازی عملی الگوی
/// Resource-Level Access که در سند ۲ (بخش ۷) طراحی شد.
/// </summary>
/// <remarks>
/// چرا این Entity تا این فاز کدنویسی نشده بود (شفافیت طبق قانون ۱۳ سند ۰):
/// تا الان هیچ Handler ای واقعاً نیاز مستقیم بهش نداشت — CreateProductCommand
/// و بقیه Slice های ماژول هسته اصلاً به سطح منبع (Resource) وابسته نبودند.
/// اولین‌جایی که این نیاز واقعی می‌شود، دقیقاً AdjustStockCommand/
/// TransferStockCommand است (طبق سناریوی سند ۳، بخش ۷.۵).
///
/// چرا جدول واسط اختصاصی (نه یک جدول Polymorphic عمومی): طبق تصمیم اصلی
/// سند ۲ (بخش ۷.۲) — Type-safe، FK واقعی، Query سریع.
/// </remarks>
public class UserWarehouseAccess : TenantEntity
{
    public Guid UserId { get; private set; }
    public Guid WarehouseId { get; private set; }

    /// <summary>
    /// سطح دسترسی — طبق سند ۲ (بخش ۷.۴): بعضی کاربران باید فقط ببینند
    /// (مثلاً یک مدیر گزارش‌گیر)، نه تغییر بدهند.
    /// </summary>
    public AccessLevel AccessLevel { get; private set; }

    public DateTime GrantedAt { get; private set; }

    /// <summary>
    /// چه کسی این دسترسی را داده — برای حسابرسی «چه کسی چه زمانی این
    /// دسترسی را اعطا کرد» (طبق سند ۲، بخش ۷.۳).
    /// </summary>
    public Guid GrantedByUserId { get; private set; }

    private UserWarehouseAccess() { }

    public static UserWarehouseAccess Create(
        Guid userId, Guid warehouseId, AccessLevel accessLevel, Guid grantedByUserId)
    {
        return new UserWarehouseAccess
        {
            UserId = userId,
            WarehouseId = warehouseId,
            AccessLevel = accessLevel,
            GrantedAt = DateTime.UtcNow,
            GrantedByUserId = grantedByUserId,
            CreatedAt = DateTime.UtcNow
        };
    }
}