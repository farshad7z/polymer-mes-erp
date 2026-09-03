using Erp.Application.Common.Models;
using FluentValidation;
using MediatR;

namespace Erp.Application.Common.Behaviors;

/// <summary>
/// یک لایه‌ی میانی (Pipeline Behavior) که قبل از رسیدن هر Command/Query به
/// Handler اصلی‌اش، تمام Validator های ثبت‌شده برای آن را اجرا می‌کند.
/// </summary>
/// <remarks>
/// چرا این کلاس لازم بود (رفع یک باگ واقعی): ثبت یک FluentValidation Validator
/// در DI Container (`AddValidatorsFromAssembly`) به‌تنهایی هیچ تضمینی نمی‌دهد
/// که آن Validator واقعاً اجرا شود — MediatR باید صراحتاً بهش گفته شود «قبل
/// از هر Handler، اول Validator های مرتبط را چک کن». این کلاس دقیقاً همان
/// نقش را ایفا می‌کند، طبق الگوی استاندارد MediatR Pipeline Behavior که در
/// سند ۲ (بخش ۲) به آن اشاره شده بود.
///
/// چرا این باید Generic باشد (کار با هر TRequest/TResponse): تا یک نسخه از
/// این کد، برای تمام ۱۴ ماژول پروژه (نه فقط Tenant/Auth) به‌طور خودکار کار
/// کند — بدون نیاز به نوشتن یک ValidationBehavior جدا برای هر ماژول.
///
/// چرا خروجی این Behavior باید با Result Pattern کل پروژه سازگار باشد: اگر
/// TResponse از نوع Result یا Result&lt;T&gt; باشد، خطای Validation باید
/// به‌جای throw کردن یک Exception خام، به همان فرمت Result.Failure(...)
/// تبدیل شود — تا Endpoint بتواند دقیقاً همان‌طور که با خطای Business دیگر
/// رفتار می‌کند، با این خطا هم رفتار کند.
/// </remarks>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        // چرا این چک اول: اگر برای این TRequest خاص هیچ Validator ای ثبت
        // نشده باشد (مثلاً یک Query ساده که نیازی به اعتبارسنجی ورودی
        // ندارد)، بی‌فایده است که منابع را صرف اجرای یک حلقه‌ی خالی کنیم.
        if (!validators.Any())
            return await next();

        var context = new ValidationContext<TRequest>(request);

        var validationResults = await Task.WhenAll(
            validators.Select(v => v.ValidateAsync(context, cancellationToken)));

        var failures = validationResults
            .SelectMany(result => result.Errors)
            .Where(error => error is not null)
            .ToList();

        if (failures.Count == 0)
            return await next();

        // چرا پیام‌های خطا با " | " به هم متصل می‌شوند (نه فقط اولین خطا):
        // اگر کاربر هم‌زمان چند فیلد را اشتباه پر کرده باشد (مثلاً هم
        // CompanyName خالی هم Subdomain نامعتبر)، بهتر است هر دو خطا را
        // یک‌جا ببیند، نه اینکه فقط اولین مشکل را رفع کند و دوباره فرم را
        // بفرستد و با خطای بعدی مواجه شود.
        var errorMessage = string.Join(" | ", failures.Select(f => f.ErrorMessage));

        return CreateFailureResponse(errorMessage);
    }

    /// <summary>
    /// خروجی خطای Validation را متناسب با نوع دقیق TResponse می‌سازد.
    /// </summary>
    /// <remarks>
    /// چرا این متد با Reflection نوشته شده: TResponse می‌تواند در ماژول‌های
    /// مختلف پروژه، Result (بدون مقدار) یا Result&lt;T&gt; (با انواع T
    /// متفاوت، مثل Result&lt;RegisterTenantResponse&gt; یا
    /// Result&lt;LoginResponse&gt;) باشد. چون C# در زمان کامپایل این کلاس
    /// Generic، نمی‌داند دقیقاً کدام T در آینده استفاده خواهد شد، از
    /// Reflection برای ساخت نمونه‌ی درست در زمان اجرا استفاده می‌شود — این
    /// دقیقاً همان الگویی است که در ErpDbContext.ApplyGlobalQueryFilters هم
    /// برای حل یک محدودیت مشابه Generic استفاده کردیم.
    /// </remarks>
    private static TResponse CreateFailureResponse(string errorMessage)
    {
        var responseType = typeof(TResponse);

        // حالت Result<T> (با مقدار بازگشتی)
        if (responseType.IsGenericType && responseType.GetGenericTypeDefinition() == typeof(Result<>))
        {
            var failureMethod = responseType.GetMethod(nameof(Result<object>.Failure));
            return (TResponse)failureMethod!.Invoke(null, [errorMessage])!;
        }

        // حالت Result ساده (بدون مقدار بازگشتی)
        if (responseType == typeof(Result))
        {
            return (TResponse)(object)Result.Failure(errorMessage);
        }

        // چرا این حالت هم لازم است: اگر یک Handler در آینده نوع خروجی
        // متفاوتی (نه Result/Result<T>) داشته باشد، این Behavior نباید
        // بی‌سروصدا شکست بخورد؛ یک Exception واضح باعث می‌شود این ناسازگاری
        // بلافاصله در توسعه کشف شود، نه در Production.
        throw new InvalidOperationException(
            $"ValidationBehavior فقط از انواع Result/Result<T> پشتیبانی می‌کند، نه {responseType.Name}.");
    }
}