using MediatR;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace Erp.Application.Common.Behaviors;

/// <summary>
/// هر Command/Query را قبل و بعد از اجرا، همراه با مدت‌زمان اجرا و نتیجه، Log می‌کند.
/// </summary>
/// <remarks>
/// چرا این پیاده‌سازی «ساده» است (طبق هشدار خود ChatGPT «از Overengineering
/// دوری کن»): فقط نام Request، مدت اجرا، و موفقیت/شکست را Log می‌کند —
/// نه یک سیستم پیچیده‌ی Structured Logging سفارشی. طبق سند ۱ (بخش ۱)،
/// Serilog به‌عنوان Provider زیرین `ILogger` استفاده می‌شود، پس این کلاس
/// فقط از `ILogger<T>` استاندارد .NET استفاده می‌کند — بدون وابستگی مستقیم
/// به Serilog API، که Application را از یک کتابخانه‌ی لاگ خاص جدا نگه می‌دارد.
///
/// چرا CorrelationId اینجا نیست (خلاف پیشنهاد ChatGPT): این یک قابلیت
/// جداگانه (نیازمند Middleware مخصوص برای تولید/انتشار یک شناسه یکتا در
/// کل چرخه‌ی درخواست) است که ارزش دارد جداگانه و با دقت بیشتر طراحی شود؛
/// اضافه‌کردن عجولانه‌اش اینجا، دقیقاً همان «چیزی که فقط برای Enterprise به
/// نظر رسیدن اضافه شود» است که هر دو (کاربر و ChatGPT) از آن پرهیز کردیم.
/// </remarks>
public sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var response = await next();
            stopwatch.Stop();

            logger.LogInformation(
                "درخواست {RequestName} در {ElapsedMilliseconds}ms با موفقیت پردازش شد.",
                requestName, stopwatch.ElapsedMilliseconds);

            return response;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            // چرا فقط نام Request Log می‌شود، نه کل محتوای آن (طبق پیشنهاد
            // ChatGPT «اطلاعات حساس مثل Password هرگز Log نشود»): چون
            // LoggingBehavior سراسری و عمومی است (روی همه Command/Query
            // پروژه اعمال می‌شود)، نمی‌داند کدام Request حاوی رمز عبور است
            // (مثلاً LoginCommand)؛ امن‌ترین رفتار پیش‌فرض، عدم Log کردن
            // خودِ Payload است، نه تلاش برای فیلتر انتخابی فیلدهای حساس.
            logger.LogError(ex,
                "درخواست {RequestName} بعد از {ElapsedMilliseconds}ms با خطا مواجه شد.",
                requestName, stopwatch.ElapsedMilliseconds);

            throw;
        }
    }
}