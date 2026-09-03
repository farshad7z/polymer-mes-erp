using Erp.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;

namespace Erp.Infrastructure.Services;

/// <summary>
/// پیاده‌سازی واقعی و نهایی ITenantProvider — طبق TODO باقی‌مانده از سند ۲
/// (بخش ۸، مرحله ۴)، جایگزین TemporaryTenantProvider.
/// </summary>
/// <remarks>
/// چرا الان (نه زودتر) این پیاده‌سازی واقعی لازم شد: تا امروز، اکثر تست‌ها
/// از طریق RegisterTenantHandler/LoginHandler انجام می‌شدند که خودشان
/// IgnoreQueryFilters داشتند (چون هنوز کاربری لاگین نبود). ولی حالا که
/// سیستم انتخاب شرکت را می‌سازیم و کاربران واقعی با JWT معتبر درخواست
/// می‌زنند، تمام Handler های محافظت‌شده (CreateUser، CreateRole، ...) باید
/// TenantId واقعی را از توکن بخوانند — TemporaryTenantProvider که همیشه
/// Guid.Empty برمی‌گرداند دیگر برای این مرحله از پروژه کافی نیست.
///
/// چرا از IHttpContextAccessor استفاده می‌شود: این تنها راه استاندارد
/// ASP.NET Core برای دسترسی به اطلاعات درخواست HTTP جاری (از جمله
/// User.Claims که توسط JwtBearer Middleware پر شده) از داخل یک سرویس
/// Scoped مثل این است.
/// </remarks>
public sealed class JwtTenantProvider(IHttpContextAccessor httpContextAccessor) : ITenantProvider
{
    public Guid GetCurrentTenantId()
    {
        var tenantIdClaim = httpContextAccessor.HttpContext?.User.FindFirst("tenant_id")?.Value;

        // چرا Guid.Empty برگردانده می‌شود (نه throw) وقتی Claim وجود ندارد:
        // برای درخواست‌های Anonymous (مثل GetTenantListForLogin که همین
        // پیام می‌سازیم)، اصلاً هیچ کاربر لاگین‌شده‌ای وجود ندارد — این حالت
        // طبیعی است، نه یک خطای سیستمی؛ Handler هایی که واقعاً به TenantId
        // معتبر نیاز دارند، خودشان (یا فیلتر چندمستأجری) این مقدار خالی را
        // به‌طور طبیعی هیچ رکوردی برنمی‌گردانند.
        return Guid.TryParse(tenantIdClaim, out var tenantId) ? tenantId : Guid.Empty;
    }
}