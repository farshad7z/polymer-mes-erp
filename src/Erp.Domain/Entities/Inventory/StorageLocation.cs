using Erp.Domain.Common;

namespace Erp.Domain.Entities.Inventory;

/// <summary>
/// یک مکان فیزیکی مشخص داخل یک انبار (مثلاً «راهرو A - قفسه ۳») — طبق
/// پیشنهاد Grok، تایید‌شده در این گفتگو با نسخه‌ی ساده (بدون سلسله‌مراتب
/// چندسطحی زون/راهرو/قفسه).
/// </summary>
/// <remarks>
/// چرا این Entity خارج از دامنه‌ی اصلی مصوب سند ۳ اضافه شد (شفافیت
/// مستندسازی): سند ۳ اصلی فقط تا سطح «موجودی در یک Warehouse» می‌رفت.
/// این Entity طبق نیاز واقعی مشتری (تایید صریح در این گفتگو) اضافه شد تا
/// ردیابی موجودی تا سطح راهرو/قفسه هم ممکن شود — این یک بسط مستند و
/// آگاهانه‌ی دامنه‌ی سند ۳ است، نه یک انحراف بی‌اجازه از آن.
///
/// چرا هیچ سلسله‌مراتب چندسطحی (WarehouseZone → Aisle → Rack) اضافه نشد
/// (تصمیم صریح این گفتگو): طبق اصل «از Overengineering دوری کن» — یک
/// سطح تخت (Warehouse → StorageLocation) برای نیاز فعلی کافی است؛ اگر
/// در آینده نیاز واقعی به سلسله‌مراتب عمیق‌تر پیدا شد، می‌توان
/// ParentLocationId مشابه ProductCategory اضافه کرد، بدون تغییر ساختاری
/// در بقیه سیستم.
///
/// چرا در Schema `inventory` (نه یک Schema جدید): این Entity مفهوماً
/// بخشی از ماژول انبار است، دقیقاً طبق تفکیک ماژولی سند ۱ (بخش ۴.۲).
/// </remarks>
public class StorageLocation : TenantEntity
{
    /// <summary>انباری که این مکان بهش تعلق داره.</summary>
    public Guid WarehouseId { get; private set; }

    /// <summary>کد کوتاه یکتا در سطح همین انبار (نه کل شرکت) — مثلاً «A-03».</summary>
    public string Code { get; private set; } = default!;

    public string Name { get; private set; } = default!;

    public LocationType LocationType { get; private set; }

    public bool IsActive { get; private set; }

    private StorageLocation() { }

    public static StorageLocation Create(Guid warehouseId, string code, string name, LocationType locationType)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("کد مکان نمی‌تواند خالی باشد.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام مکان نمی‌تواند خالی باشد.", nameof(name));

        return new StorageLocation
        {
            WarehouseId = warehouseId,
            Code = code,
            Name = name,
            LocationType = locationType,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
    }

    /// <summary>
    /// غیرفعال‌سازی یک مکان (مثلاً هنگام بازچینی فیزیکی انبار) — بدون
    /// حذف، تا تاریخچه‌ی StockMovement های مرتبط با آن دست‌نخورده بماند.
    /// </summary>
    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        UpdatedAt = DateTime.UtcNow;
    }
}