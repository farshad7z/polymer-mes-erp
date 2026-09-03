namespace Erp.Domain.Entities.Inventory;

/// <summary>
/// نقش عملیاتی یک مکان فیزیکی داخل انبار — طبق پیشنهاد Grok (تایید‌شده در این گفتگو).
/// </summary>
public enum LocationType
{
    /// <summary>محل تخلیه‌ی اولیه کالای واردشده، پیش از انتقال به محل نگه‌داری اصلی.</summary>
    Receiving,

    /// <summary>محل اصلی نگه‌داری موجودی.</summary>
    Storage,

    /// <summary>محل چیدن کالا برای آماده‌سازی سفارش خروجی.</summary>
    Picking,

    /// <summary>محل نهایی قبل از بارگیری و ارسال.</summary>
    Shipping,

    /// <summary>محل نگه‌داری موقت کالای مشکوک/رد‌شده کیفی، تا تصمیم‌گیری نهایی.</summary>
    Quarantine,

    Other
}