namespace Erp.Shared.Contracts.Common;

/// <summary>
/// فرمت استاندارد پاسخ خطا برای کل API — طبق پیشنهاد #۶ ChatGPT.
/// </summary>
/// <remarks>
/// چرا Code (یک شناسه ماشین‌خوان) کنار Message (پیام انسان‌خوان فارسی) است:
/// Message برای نمایش مستقیم به کاربر است (طبق الگوی فارسی کل این پروژه)؛
/// Code برای منطق برنامه‌نویسی سمت کلاینت است — مثلاً اگر بخواهیم در آینده
/// روی یک کد خطای خاص (مثل "ROLE_CONCURRENCY_CONFLICT") رفتار ویژه‌ای پیاده
/// کنیم (مثلاً نمایش دکمه «بارگذاری مجدد») بدون نیاز به Parse کردن متن فارسی.
/// </remarks>
public sealed record ErrorResponse(string Code, string Message);