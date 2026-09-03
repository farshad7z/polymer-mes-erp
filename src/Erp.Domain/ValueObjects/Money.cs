namespace Erp.Domain.ValueObjects;

/// <summary>
/// Value Object پول — طبق سند ۲، بخش ۱. جلوگیری از جمع/تفریق سهوی بین
/// ارزهای مختلف در سطح Domain، نه بعد از تولید یک گزارش مالی اشتباه.
/// </summary>
public sealed record Money
{
    public decimal Amount { get; }
    public string CurrencyCode { get; }

    private Money(decimal amount, string currencyCode)
    {
        Amount = amount;
        CurrencyCode = currencyCode;
    }

    /// <remarks>
    /// این متد همیشه مقدار را به ۴ رقم اعشار گرد می‌کرد
    /// (Math.Round(amount, 4))، بدون توجه به اینکه سند ۲ (بخش ۱) دقت
    /// متفاوتی برای ارزهای مختلف تعریف کرده: ریال باید ۲ رقم، ارز خارجی
    /// ۴ رقم. یعنی این متد برای مبالغ ریالی، خودش عملاً یک باگ (دقت
    /// اضافه‌ی نادرست) تولید می‌کرد که با سند مصوب پروژه در تناقض بود.
    ///
    /// راه‌حل: دیگر هیچ گرد‌کردنی در این سطح (Domain) انجام نمی‌شود؛ مقدار
    /// دقیق و کامل نگه‌داری می‌شود. گرد‌کردن نهایی به دو جای مناسب‌تر
    /// واگذار می‌شود:
    /// ۱. ستون دیتابیس (HasPrecision در هر EntityConfiguration، که
    ///    می‌تواند per-context با دقت متفاوت تنظیم شود)
    /// ۲. لایه‌ی نمایش (Presentation)، هنگام فرمت‌کردن برای نمایش به کاربر
    ///
    /// محدودیت شناخته‌شده (صادقانه ثبت می‌شود، نه راه‌حل کامل): این
    /// Value Object هنوز دقت را بر اساس خود CurrencyCode به‌طور پویا
    /// انتخاب نمی‌کند (مثلاً IRR=2 رقم در برابر USD=4 رقم به‌صورت خودکار)؛
    /// این یک بهبود آینده است که در صورت نیاز واقعی (مثلاً وقتی چند ارز
    /// هم‌زمان به‌طور فعال استفاده شوند) باید جداگانه طراحی شود.
    /// </remarks>
    public static Money Create(decimal amount, string currencyCode)
    {
        if (amount < 0)
            throw new ArgumentException("مبلغ نمی‌تواند منفی باشد.", nameof(amount));

        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Length != 3)
            throw new ArgumentException("کد ارز باید مطابق استاندارد ISO 4217 باشد.", nameof(currencyCode));

        return new Money(amount, currencyCode.ToUpperInvariant());
    }

    public static Money Zero(string currencyCode) => Create(0, currencyCode);

    public Money Add(Money other)
    {
        EnsureSameCurrency(other);
        return Create(Amount + other.Amount, CurrencyCode);
    }

    public Money Subtract(Money other)
    {
        EnsureSameCurrency(other);
        return Create(Amount - other.Amount, CurrencyCode);
    }

    private void EnsureSameCurrency(Money other)
    {
        if (CurrencyCode != other.CurrencyCode)
            throw new InvalidOperationException("امکان محاسبه بین دو ارز متفاوت بدون تبدیل وجود ندارد.");
    }
}