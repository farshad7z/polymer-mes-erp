namespace Erp.Application.Common.Models;

/// <summary>
/// نتیجه‌ی یک عملیات که می‌تواند موفق باشد (با مقدار) یا ناموفق (با پیام خطا).
/// </summary>
/// <remarks>
/// چرا این کلاس در کل پروژه استفاده می‌شود (طبق سند ۲، بخش ۳): خطای Business
/// (مثل «کد کالا تکراری است» یا «زیردامنه قبلاً استفاده شده») یک اتفاق
/// قابل‌پیش‌بینی و بخشی از منطق عادی برنامه است، نه یک استثنای سیستمی. پرتاب
/// Exception برای این موارد هم از نظر عملکردی هزینه‌ی اضافه دارد (در .NET،
/// throw/catch گران است) و هم Control Flow کد را کمتر خوانا می‌کند. با
/// Result، Handler صراحتاً می‌گوید «این عملیات ممکن است شکست بخورد، و این
/// یک اتفاق عادی است»، و Endpoint بر اساس IsSuccess تصمیم می‌گیرد چه پاسخ
/// HTTP‌ای برگرداند.
///
/// چرا Exception هنوز برای خطاهای واقعاً غیرمنتظره استفاده می‌شود (نه اینجا
/// جایگزین کامل آن): یک خطای دیتابیس قطع‌شده یا یک Null Reference واقعی،
/// اتفاقی نیست که Handler «انتظارش را داشته باشد»؛ این‌ها باید توسط
/// GlobalExceptionHandler (سند ۷) گرفته شوند، نه با Result مدل‌سازی شوند.
/// </remarks>
public class Result<T>
{
    public bool IsSuccess { get; }
    public T? Value { get; }
    public string? ErrorMessage { get; }

    private Result(bool isSuccess, T? value, string? errorMessage)
    {
        IsSuccess = isSuccess;
        Value = value;
        ErrorMessage = errorMessage;
    }

    public static Result<T> Success(T value) => new(true, value, null);
    public static Result<T> Failure(string errorMessage) => new(false, default, errorMessage);
}

/// <summary>
/// نسخه‌ی بدون مقدار بازگشتی — برای عملیاتی که فقط موفقیت/شکست مهم است
/// (مثلاً DeactivateUserCommand که چیزی جز تایید انجام‌شدن برنمی‌گرداند).
/// </summary>
public class Result
{
    public bool IsSuccess { get; }
    public string? ErrorMessage { get; }

    private Result(bool isSuccess, string? errorMessage)
    {
        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
    }

    public static Result Success() => new(true, null);
    public static Result Failure(string errorMessage) => new(false, errorMessage);
}