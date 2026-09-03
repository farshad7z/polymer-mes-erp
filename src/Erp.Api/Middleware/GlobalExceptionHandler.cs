using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Erp.Api.Middleware;

/// <summary>
/// گیرنده‌ی سراسری تمام Exception های مدیریت‌نشده — طبق سند ۷ (بخش ۱۰).
/// </summary>
/// <remarks>
/// چرا این جدا از Result Pattern است (نه جایگزین آن): طبق سند ۲ (بخش ۳)،
/// Result Pattern برای خطاهای Business قابل‌پیش‌بینی است (مثل «SKU تکراری
/// است») که Handler ها صراحتاً با Result.Failure(...) برمی‌گردانند. این
/// کلاس فقط برای خطاهای واقعاً غیرمنتظره (قطعی دیتابیس، Null Reference
/// ناخواسته، یا استثناهای سفارشی مثل PlanRestrictionException که به‌عمد با
/// throw پرتاب می‌شوند چون در امضای Generic قابل بیان با Result نبودند) است.
///
/// چرا خروجی طبق استاندارد RFC 7807 (ProblemDetails) است: طبق سند ۷ (بخش
/// ۱۰)، این فرمت استاندارد صنعتی برای گزارش خطای HTTP است — کلاینت (Blazor)
/// می‌تواند بدون نیاز به Parse سفارشی، این فرمت را تشخیص دهد.
/// </remarks>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // چرا خطا همیشه Log می‌شود، حتی اگر پاسخ کاربرپسند به کلاینت
        // برگردانده شود: بدون این Log، هیچ راهی برای تیم پشتیبانی (طبق سند
        // ۷، بخش ۱۳ — برنامه واکنش به حادثه) برای تشخیص علت واقعی مشکل در
        // Production وجود نداشت.
        logger.LogError(exception, "خطای مدیریت‌نشده در پردازش درخواست {Path}", httpContext.Request.Path);

        var (statusCode, title) = MapExceptionToResponse(exception);

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            // چرا Detail فقط در محیط Development نمایش داده می‌شود (طبق
            // سند ۷، بخش ۲.۱ — Security Misconfiguration): نمایش پیام خام
            // Exception به کاربر نهایی در Production می‌تواند جزئیات
            // داخلی حساس (نام جدول، ساختار کوئری) را افشا کند.
            Detail = httpContext.RequestServices
                .GetRequiredService<IHostEnvironment>().IsDevelopment()
                ? exception.Message
                : null,
            Instance = httpContext.Request.Path
        };

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        return true;
    }

    /// <summary>
    /// نگاشت نوع دقیق Exception به کد HTTP مناسب — طبق سند ۱۴ (بخش ۷)،
    /// PlanRestrictionException باید 402 (Payment Required) برگرداند، نه
    /// یک 500 عمومی که کاربر را گیج می‌کند.
    /// </summary>
    private static (int StatusCode, string Title) MapExceptionToResponse(Exception exception) => exception switch
    {
        Erp.Application.Common.Exceptions.PlanRestrictionException =>
            (StatusCodes.Status402PaymentRequired, "این قابلیت در پلن اشتراک فعلی شما در دسترس نیست."),

        UnauthorizedAccessException =>
            (StatusCodes.Status403Forbidden, "شما اجازه دسترسی به این منبع را ندارید."),

        // چرا یک fallback عمومی برای همه‌چیز دیگر: هر Exception ناشناخته‌ی
        // دیگر (که Handler خاصی برایش تعریف نکرده‌ایم) باید همچنان یک پاسخ
        // معتبر و امن بگیرد، نه اینکه سرور بدون پاسخ بماند یا Stack Trace خام
        // به کلاینت برگردد.
        _ => (StatusCodes.Status500InternalServerError, "خطای غیرمنتظره‌ای رخ داد. لطفاً بعداً دوباره تلاش کنید.")
    };
}