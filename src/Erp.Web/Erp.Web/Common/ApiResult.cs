namespace Erp.Web.Common;

/// <summary>
/// نسخه‌ی مستقل الگوی Result، مخصوص لایه‌ی Erp.Web.
/// </summary>
/// <remarks>
/// چرا این کلاس با Erp.Application.Common.Models.Result تکراری به‌نظر
/// می‌رسد ولی جداست (اصلاح معماری این گفتگو): طبق قانون رفرنس سند ۱
/// (بخش ۳)، Erp.Web هرگز نباید مستقیم به Erp.Application رفرنس بدهد —
/// حتی برای یک کلاس به‌ظاهر بی‌ضرر مثل Result. این یک تکرار کوچک و عمدی
/// کد است (نه یک اشتباه) تا مرز معماری بین «سرور» و «کلاینت» کاملاً مستقل
/// و قابل تغییر جداگانه بماند — دقیقاً همان فلسفه‌ای که Erp.Shared/Contracts
/// را (به‌جای استفاده مستقیم از DTO های Application) ایجاد کردیم.
/// </remarks>
public sealed class ApiResult<T>
{
    public bool IsSuccess { get; }
    public T? Value { get; }
    public string? ErrorMessage { get; }

    private ApiResult(bool isSuccess, T? value, string? errorMessage)
    {
        IsSuccess = isSuccess;
        Value = value;
        ErrorMessage = errorMessage;
    }

    public static ApiResult<T> Success(T value) => new(true, value, null);
    public static ApiResult<T> Failure(string errorMessage) => new(false, default, errorMessage);
}

public sealed class ApiResult
{
    public bool IsSuccess { get; }
    public string? ErrorMessage { get; }

    private ApiResult(bool isSuccess, string? errorMessage)
    {
        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
    }

    public static ApiResult Success() => new(true, null);
    public static ApiResult Failure(string errorMessage) => new(false, errorMessage);
}