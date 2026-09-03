using Erp.Domain.Common;
using Erp.Domain.ValueObjects;

namespace Erp.Domain.Entities.Inventory;

/// <summary>
/// یک کالای قابل موجودی‌گیری — قلب ماژول انبار، طبق سند ۳، بخش ۳.
/// </summary>
/// <remarks>
/// چرا BaseUnitOfMeasureId هرگز بعد از اولین StockMovement قابل تغییر
/// نیست (این قانون در Handler مربوطه، نه اینجا، enforce می‌شود چون نیاز
/// به کوئری روی StockMovement دارد که خارج از قلمرو Domain است): تمام
/// موجودی ثبت‌شده تا آن لحظه بر اساس واحد قدیم محاسبه شده؛ تغییر واحد پایه
/// این تاریخچه را بی‌معنا می‌کند.
/// </remarks>
public class Product : TenantEntity
{
    /// <summary>کد انسان‌خوان کالا — برای گزارش، بارکد، مکاتبات. یکتا در سطح Tenant.</summary>
    public string Sku { get; private set; } = default!;

    public string Name { get; private set; } = default!;
    public string? Description { get; private set; }
    public string? Barcode { get; private set; }

    public Guid CategoryId { get; private set; }

    /// <summary>
    /// واحدی که موجودی این کالا همیشه بر اساسش در StockMovement ذخیره
    /// می‌شود — پایه‌ی کل سیستم تبدیل واحد (سند ۳، بخش ۴).
    /// </summary>
    public Guid BaseUnitOfMeasureId { get; private set; }

    /// <summary>
    /// آخرین/میانگین قیمت خرید — مبنای گزارش ارزش موجودی.
    /// چرا از Money Value Object استفاده شده (نه decimal خام): طبق سند ۲
    /// (بخش ۱)، جلوگیری از قاطی‌شدن سهوی ارزهای مختلف در محاسبات.
    /// </summary>
    public Money CostPrice { get; private set; } = default!;

    /// <summary>
    /// پایه هشدار کمبود موجودی — بدون این، تشخیص «کِی سفارش خرید بزنیم»
    /// کاملاً دستی می‌ماند.
    /// </summary>
    public decimal MinimumStockLevel { get; private set; }

    /// <summary>
    /// ویژگی‌های پویا و اختصاصی این کالا که در Schema ثابت پروژه جا نمی‌شوند
    /// (مثلاً برای صنایع مختلف، فیلدهای متفاوتی لازم است: رنگ/سایز برای
    /// پوشاک، دانسیته/رنگ برای پلیمر). به‌صورت متن JSON خام ذخیره می‌شود.
    /// </summary>
    /// <remarks>
    /// چرا این فیلد لازم است (رفع مشکل #۶ Grok، سازگار با اصل Data-Driven
    /// تکرارشونده در اسناد ۱۰-۱۲): این پروژه برای «هر نوع تولید» طراحی شده
    /// (طبق سند ۱)؛ به‌جای تعریف صدها ستون اختصاصی برای هر صنعت ممکن، یک
    /// فیلد JSONB انعطاف‌پذیر، هر شرکت را قادر می‌کند ویژگی‌های خاص خودش را
    /// بدون نیاز به Migration دیتابیس جدید اضافه کند.
    ///
    /// چرا این فیلد به‌صورت string خام در Domain نگه‌داری می‌شود (نه یک شیء
    /// C# قوی‌تایپ‌شده): Domain نباید ساختار داخلی این JSON را بشناسد (چون
    /// این ساختار بین شرکت‌ها/صنایع متفاوت است و خارج از قلمرو منطق دامنه‌ی
    /// این پروژه است)؛ خود string فقط حامل داده است، اعتبارسنجی و تفسیر آن
    /// (اگر لازم شد) مسئولیت لایه‌ی Application/Presentation است.
    /// </remarks>
    public string? CustomAttributesJson { get; private set; }

    public bool IsActive { get; private set; }

    private Product() { }

    /// <param name="minimumStockLevel">باید بزرگ‌تر یا مساوی صفر باشد.</param>
    public static Product Create(
        string sku, string name, string? description, string? barcode,
        Guid categoryId, Guid baseUnitOfMeasureId, Money costPrice, decimal minimumStockLevel)
    {
        if (string.IsNullOrWhiteSpace(sku))
            throw new ArgumentException("کد کالا (SKU) نمی‌تواند خالی باشد.", nameof(sku));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام کالا نمی‌تواند خالی باشد.", nameof(name));

        if (minimumStockLevel < 0)
            throw new ArgumentException("حداقل موجودی نمی‌تواند منفی باشد.", nameof(minimumStockLevel));

        return new Product
        {
            Sku = sku,
            Name = name,
            Description = description,
            Barcode = barcode,
            CategoryId = categoryId,
            BaseUnitOfMeasureId = baseUnitOfMeasureId,
            CostPrice = costPrice,
            MinimumStockLevel = minimumStockLevel,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
    }

    /// <summary>
    /// غیرفعال‌سازی کالای متروک — طبق قانون کلی پروژه، بدون از‌دست‌دادن
    /// تاریخچه فروش/موجودی آن.
    /// </summary>
    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// به‌روزرسانی قیمت خرید — متد جدا از Update عمومی، چون این تغییر
    /// معمولاً از یک رویداد مشخص (خرید جدید) می‌آید و ممکن است در آینده
    /// نیاز به منطق اضافی (مثل میانگین‌گیری وزنی با موجودی قبلی) پیدا کند.
    /// </summary>
    public void UpdateCostPrice(Money newCostPrice)
    {
        CostPrice = newCostPrice;
        UpdatedAt = DateTime.UtcNow;
    }



    /// <summary>
    /// به‌روزرسانی اطلاعات پایه‌ی کالا — طبق اصل Rich Domain Model (سند ۱،
    /// بخش ۷)، این متد جایگزین یک Setter عمومی می‌شود تا هر تغییر از یک مسیر
    /// کنترل‌شده و اعتبارسنجی‌شده عبور کند.
    /// </summary>
    /// <remarks>
    /// چرا این متد لازم بود (رفع مشکل #۴ Grok): نسخه‌ی قبلی فقط UpdateCostPrice
    /// و Deactivate را داشت — هیچ راهی برای اصلاح یک اشتباه تایپی در Name یا
    /// به‌روزرسانی MinimumStockLevel (بدون نیاز به تغییر کل کالا) وجود نداشت؛
    /// این یک Gap واقعی در عملیات روزمره‌ی مدیریت کالا بود.
    ///
    /// چرا Sku/CategoryId/BaseUnitOfMeasureId اینجا نیستند (فقط Name/Description/
    /// Barcode/MinimumStockLevel قابل تغییرند): طبق قوانین جداگانه هرکدام —
    /// Sku معمولاً بعد از ایجاد نباید تغییر کند (به بارکد چاپی/مکاتبات وابسته
    /// است)، BaseUnitOfMeasureId هرگز بعد از اولین StockMovement قابل تغییر
    /// نیست (طبق کامنت بالای همین کلاس)، و تغییر CategoryId یک عملیات جدا و
    /// معنادار («جابه‌جایی دسته‌بندی») است که شایسته‌ی متد اختصاصی خودش در
    /// آینده است، نه بخشی از یک آپدیت عمومی.
    /// </remarks>
    public void UpdateBasicInfo(string name, string? description, string? barcode, decimal minimumStockLevel)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("نام کالا نمی‌تواند خالی باشد.", nameof(name));

        if (minimumStockLevel < 0)
            throw new ArgumentException("حداقل موجودی نمی‌تواند منفی باشد.", nameof(minimumStockLevel));

        Name = name;
        Description = description;
        Barcode = barcode;
        MinimumStockLevel = minimumStockLevel;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// تنظیم/به‌روزرسانی ویژگی‌های پویای این کالا.
    /// </summary>
    /// <param name="customAttributesJson">
    /// یک رشته JSON معتبر، یا null برای پاک‌کردن کامل ویژگی‌های سفارشی.
    /// اعتبارسنجی فرمت JSON در این متد انجام نمی‌شود (طبق دلیل بالا، مسئولیت
    /// Application/Presentation است)؛ این متد فقط مقدار را ذخیره می‌کند.
    /// </param>
    public void SetCustomAttributes(string? customAttributesJson)
    {
        CustomAttributesJson = customAttributesJson;
        UpdatedAt = DateTime.UtcNow;
    }
}