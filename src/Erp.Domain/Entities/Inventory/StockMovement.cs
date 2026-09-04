using Erp.Domain.Common;
using Erp.Domain.ValueObjects;

namespace Erp.Domain.Entities.Inventory;

/// <summary>
/// دفتر رسمی و تغییرناپذیر (Immutable Ledger) تمام تغییرات موجودی — طبق سند ۳، بخش ۳.
/// قلب کل ماژول انبار و مبنای محاسبات موجودی، قیمت‌گذاری و گزارش‌گیری.
/// </summary>
/// <remarks>
/// <para><b>قانون طلایی (مطابق با سند ۳، بخش ۷.۱ و سند ۴، بخش ۲):</b></para>
/// این Entity فقط ایجاد (Create) می‌شود و هرگز به‌روزرسانی (Update) یا حذف (Delete) نمی‌گردد.
/// این دفتر رسمی و قانونی موجودی سازمان است؛ هرگونه ویرایش در تاریخچه، امکان دستکاری و
/// از بین‌رفتن قابلیت حسابرسی (Audit Trail) را فراهم می‌کند. اصلاح اشتباهات تنها از طریق
/// ثبت یک رکورد جدید با <see cref="ReferenceType.Reversal"/> و ارجاع به رکورد اصلی مجاز است.
/// <para/>
/// <b>طراحی مقدار (Quantity) و جهت (MovementType):</b>
/// <list type="bullet">
/// <item><b>Quantity</b> همیشه به <b>واحد پایه‌ی کالا (BaseUnitOfMeasure)</b> ذخیره می‌شود و مقدار آن <b>همیشه مثبت</b> است.</item>
/// <item><b>جهت</b> تغییر موجودی (ورود یا خروج) توسط <see cref="MovementType"/> مشخص می‌شود.</item>
/// <item>این طراحی باعث می‌شود محاسبات جمع (SUM) روی این جدول برای گزارش‌ها و موجودی لحظه‌ای،
/// ساده، سریع و بدون ابهام باشد.</item>
/// </list>
/// <para/>
/// <b>Snapshot قیمت (UnitCost):</b>
/// قیمت واحد در لحظه‌ی ثبت تراکنش به‌صورت یک <see cref="Money"/> (شامل ارز) ذخیره می‌شود.
/// این مقدار مستقل از تغییرات بعدی <see cref="Product.CostPrice"/> است و مبنای محاسبه‌ی
/// ارزش موجودی در صورت‌های مالی (سند ۴) و گزارش‌های بهای تمام‌شده می‌باشد.
/// </remarks>
public class StockMovement : TenantEntity
{
    /// <summary>شناسه‌ی کالایی که موجودی آن تغییر کرده است.</summary>
    public Guid ProductId { get; private set; }

    /// <summary>شناسه‌ی انباری که تراکنش در آن ثبت شده است.</summary>
    public Guid WarehouseId { get; private set; }

    /// <summary>
    /// شناسه‌ی مکان دقیق‌تر داخل انبار (در صورت استفاده از <see cref="StorageLocation"/>).
    /// </summary>
    /// <remarks>
    /// طبق تصمیم معماری پروژه (بسط سند ۳ با موجودیت StorageLocation)، این فیلد اختیاری است
    /// تا شرکت‌هایی که به این سطح از دقت نیاز ندارند، مجبور به انتخاب آن نباشند.
    /// </remarks>
    public Guid? StorageLocationId { get; private set; }

    /// <summary>
    /// نوع حرکت و جهت تغییر موجودی — شامل مقادیر <see cref="MovementType.In"/>،
    /// <see cref="MovementType.Out"/>، <see cref="MovementType.TransferIn"/>،
    /// <see cref="MovementType.TransferOut"/>، <see cref="MovementType.AdjustmentIn"/>
    /// و <see cref="MovementType.AdjustmentOut"/>.
    /// </summary>
    public MovementType MovementType { get; private set; }

    /// <summary>
    /// مقدار تغییر موجودی، <b>همیشه بر اساس واحد پایه‌ی کالا</b> و <b>همیشه مثبت</b>.
    /// </summary>
    /// <remarks>
    /// جهت تغییر (افزایش یا کاهش) توسط <see cref="MovementType"/> مشخص می‌شود.
    /// این طراحی باعث می‌شود کوئری‌های جمع‌بندی (SUM) بدون نیاز به بررسی علامت، ساده و کارآمد باشند.
    /// </remarks>
    public decimal Quantity { get; private set; }

    /// <summary>
    /// قیمت هر واحد کالا در لحظه‌ی ثبت تراکنش — یک Snapshot مستقل از تغییرات بعدی قیمت کالا.
    /// </summary>
    /// <remarks>
    /// این فیلد از نوع <see cref="ValueObjects.Money"/> است تا همزمان مقدار و ارز را به‌صورت
    /// نوع‌ایمن (Type-Safe) نگهداری کند و از محاسبات اشتباه بین ارزهای مختلف جلوگیری نماید.
    /// مبنای محاسبه‌ی ارزش موجودی در گزارش‌های مالی و حسابداری بهای تمام‌شده (سند ۴) است.
    /// </remarks>
    public Money UnitCost { get; private set; } = default!;

    /// <summary>
    /// منشأ ایجاد این تراکنش — مشخص می‌کند که این تغییر موجودی ناشی از چه فرآیند تجاری
    /// (خرید، فروش، انتقال، تنظیم دستی، برگشت و ...) بوده است.
    /// </summary>
    /// <seealso cref="ReferenceType"/>
    public ReferenceType ReferenceType { get; private set; }

    /// <summary>
    /// شناسه‌ی سند مرتبط با این تراکنش (مانند شماره سفارش خرید، سفارش فروش، دستور تولید و ...).
    /// </summary>
    /// <remarks>
    /// این فیلد امکان ردیابی کامل (Traceability) از تراکنش موجودی تا سند اصلی را فراهم می‌کند
    /// و در فرآیندهای حسابرسی و تطابق (Reconciliation) حیاتی است.
    /// </remarks>
    public Guid? ReferenceId { get; private set; }

    /// <summary>
    /// شناسه‌ی تراکنش مرتبط — برای اتصال دو طرف یک انتقال (Transfer) یا ارجاع به تراکنش اصلی
    /// در هنگام برگشت (Reversal).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><b>در انتقال (Transfer):</b> تراکنش <c>TransferIn</c> از طریق این فیلد به <c>TransferOut</c> مرتبط می‌شود.</item>
    /// <item><b>در برگشت (Reversal):</b> تراکنش اصلاحی از طریق این فیلد به تراکنش اصلی ارجاع می‌دهد.</item>
    /// </list>
    /// این ارتباط، امکان ردیابی زنجیره‌ای تراکنش‌ها را فراهم می‌کند.
    /// </remarks>
    public Guid? RelatedMovementId { get; private set; }

    /// <summary>
    /// توضیحات اختیاری برای ثبت اطلاعات تکمیلی یا علت ثبت تراکنش.
    /// </summary>
    public string? Note { get; private set; }

    /// <summary>
    /// نسخه‌ی علامت‌دار Quantity — مثبت برای In/TransferIn/AdjustmentIn،
    /// منفی برای Out/TransferOut/AdjustmentOut.
    /// </summary>
    /// <remarks>
    /// ⚠️ چرا این فیلد اضافه شد (رفع ریسک واگرایی این گفتگو): قبل از این،
    /// «جهت» هر MovementType در دو جای مستقل کد باید تعریف می‌شد — یکی در
    /// StockLevelCalculator (برای Handler ها)، یکی در هر Query تجمیعی SQL
    /// که برای گزارش‌ها نوشته می‌شد (چون EF Core نمی‌تواند فراخوانی یک متد
    /// C# دلخواه با switch expression را به SQL ترجمه کند). این یعنی اگر
    /// یک MovementType جدید اضافه می‌شد و یکی از این دو جا فراموش می‌شد،
    /// گزارش‌ها و محاسبات Handler ها بی‌سروصدا (بدون Exception) با هم واگرا می‌شدند.
    ///
    /// راه‌حل: «جهت» فقط یک‌بار، همین‌جا و فقط همین‌جا (در لحظه‌ی Create)
    /// تصمیم‌گیری و به‌صورت یک عدد ساده ذخیره می‌شود. از این به بعد، هر
    /// محاسبه‌ی موجودی (چه در C#، چه در SQL) فقط یک SUM ساده روی همین ستون
    /// است — بدون نیاز به دانستن اینکه AdjustmentIn یعنی چه، چون این تصمیم
    /// از قبل و برای همیشه در این عدد "منجمد" شده است.
    /// </remarks>
    public decimal SignedQuantity { get; private set; }

    private StockMovement() { }

    /// <summary>
    /// تنها روش مجاز برای ایجاد یک رکورد جدید <see cref="StockMovement"/>.
    /// </summary>
    /// <param name="productId">شناسه‌ی کالا.</param>
    /// <param name="warehouseId">شناسه‌ی انبار.</param>
    /// <param name="storageLocationId">شناسه‌ی مکان دقیق‌تر در انبار (اختیاری).</param>
    /// <param name="movementType">نوع حرکت و جهت تغییر موجودی.</param>
    /// <param name="quantity">مقدار تغییر (همیشه مثبت و بر اساس واحد پایه‌ی کالا).</param>
    /// <param name="unitCost">قیمت هر واحد در لحظه‌ی ثبت.</param>
    /// <param name="referenceType">منشأ ایجاد تراکنش.</param>
    /// <param name="referenceId">شناسه‌ی سند مرتبط (اختیاری).</param>
    /// <param name="relatedMovementId">شناسه‌ی تراکنش مرتبط (اختیاری).</param>
    /// <param name="note">توضیحات اختیاری.</param>
    /// <returns>یک رکورد جدید و معتبر از <see cref="StockMovement"/>.</returns>
    /// <exception cref="ArgumentException">
    /// اگر مقدار <paramref name="quantity"/> کمتر یا مساوی صفر باشد، این استثنا پرتاب می‌شود.
    /// </exception>
    /// <remarks>
    /// <para><b>چرا این متد عمومی و ساده است (نه متدهای جداگانه برای هر نوع حرکت):</b></para>
    /// منطق پیچیده‌تر کسب‌وکار مانند بررسی موجودی کافی، هماهنگی دو طرف انتقال (Transfer)
    /// یا اعتبارسنجی برگشت (Reversal) در سطح <b>Handler</b> (لایه‌ی Application) پیاده‌سازی می‌شود.
    /// این متد فقط تضمین می‌کند که رکورد از همان ابتدا از نظر ساختاری معتبر باشد.
    /// <para/>
    /// <b>مطابق با سند ۳، بخش ۷.۱ و سند ۴، بخش ۲:</b>
    /// هر تراکنش موجودی باید حداقل دارای ProductId، WarehouseId، MovementType، Quantity و UnitCost باشد.
    /// سایر فیلدها بسته به سناریو می‌توانند پر یا خالی بمانند.
    /// </remarks>
    public static StockMovement Create(
        Guid productId,
        Guid warehouseId,
        Guid? storageLocationId,
        MovementType movementType,
        decimal quantity,
        Money unitCost,
        ReferenceType referenceType,
        Guid? referenceId,
        Guid? relatedMovementId,
        string? note)
    {
        if (quantity <= 0)
            throw new ArgumentException("مقدار تراکنش موجودی باید بزرگ‌تر از صفر باشد.", nameof(quantity));

        // ⚠️ تنها و یگانه جایی در کل پروژه که «جهت» یک MovementType تعیین
        // می‌شود — طبق دلیل کامل بالای Property مربوطه.
        var signedQuantity = movementType is MovementType.In or MovementType.TransferIn or MovementType.AdjustmentIn
            ? quantity
            : -quantity;

        return new StockMovement
        {
            ProductId = productId,
            WarehouseId = warehouseId,
            StorageLocationId = storageLocationId,
            MovementType = movementType,
            Quantity = quantity,
            SignedQuantity = signedQuantity,
            UnitCost = unitCost,
            ReferenceType = referenceType,
            ReferenceId = referenceId,
            RelatedMovementId = relatedMovementId,
            Note = note,
            CreatedAt = DateTime.UtcNow
        };
    }
}