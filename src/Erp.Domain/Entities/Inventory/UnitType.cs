namespace Erp.Domain.Entities.Inventory;

/// <summary>
/// طبقه‌بندی فیزیکی یک واحد اندازه‌گیری — طبق سند ۳، بخش ۳.
/// </summary>
/// <remarks>
/// چرا این Enum لازم است: این دقیقاً پایه‌ی اعتبارسنجی ProductUnitConversion
/// است — بدون آن، هیچ مانعی برای تعریف اشتباه «تبدیل کیلوگرم به متر» وجود
/// نداشت. یک Handler که ProductUnitConversion می‌سازد، باید چک کند
/// UnitType واحد پایه و واحد فرعی یکسان باشند (این چک در قدم بعدی، هنگام
/// ساخت Slice مربوطه، پیاده می‌شود).
/// </remarks>
public enum UnitType
{
    Weight,
    Volume,
    Count,
    Length
}