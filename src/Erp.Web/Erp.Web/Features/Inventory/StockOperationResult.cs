namespace Erp.Web.Features.Inventory;

/// <summary>
/// نتیجه‌ی مشترک عملیات تنظیم/انتقال موجودی — طبق رفع لاگ #۱۸.
/// </summary>
/// <remarks>
/// چرا این یه Record جدا در سطح Feature است (نه یک Contract در
/// Erp.Shared): این یک نوع کاملاً داخلی UI است (فقط بین دو Dialog و
/// صفحه‌ی والدشان رد و بدل می‌شود، هرگز روی HTTP سفر نمی‌کند) — طبق اصل
/// «فقط چیزی که واقعاً بین Api/Web رد و بدل می‌شود در Shared قرار
/// می‌گیرد»، این‌جا جایش نیست.
/// </remarks>
public sealed record StockOperationResult(
    Guid ProductId, string ProductName, Guid WarehouseId, string WarehouseName, decimal FinalQuantity);