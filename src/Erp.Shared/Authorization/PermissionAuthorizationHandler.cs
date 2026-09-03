using Microsoft.AspNetCore.Authorization;

namespace Erp.Shared.Authorization;

/// <summary>
/// بررسی می‌کند آیا کاربر جاری، Permission Code لازم برای این درخواست را دارد یا نه.
/// </summary>
/// <remarks>
/// چرا این بررسی از روی Claim های خود JWT انجام می‌شود، نه با یک کوئری
/// جدید به دیتابیس: طبق سند ۲ (بخش ۷ گفتگو)، لیست Permission های کاربر
/// هنگام Login/RegisterTenant یک‌بار محاسبه (از طریق User→UserRole→Role→
/// RolePermission→Permission) و به‌صورت چند Claim مستقل با نوع "permission"
/// داخل JWT قرار می‌گیرد. این یعنی هر درخواست بعدی، بدون هیچ Round-trip
/// اضافه به دیتابیس، می‌تواند این چک را فقط از روی محتوای خود توکن انجام دهد
/// — که هم سریع‌تر است هم بار دیتابیس را برای پرتکرارترین عملیات (چک دسترسی
/// در هر درخواست) کاهش می‌دهد.
///
/// هزینه‌ی این تصمیم (که آگاهانه پذیرفته شده): اگر دسترسی یک کاربر میان‌ِ
/// یک Session تغییر کند (مثلاً Admin یک Permission را از نقش او حذف کند)،
/// این تغییر تا صدور Access Token بعدی (حداکثر ۳۰ دقیقه، طبق طول عمر توکن
/// در سند ۲) اعمال نمی‌شود — این محدودیت طبیعی توکن‌های Stateless است که
/// در سند ۲ (سناریو ۳) هم به آن اشاره شده بود.
/// </remarks>
public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var hasPermission = context.User.Claims
            .Any(c => c.Type == "permission" && c.Value == requirement.PermissionCode);

        if (hasPermission)
            context.Succeed(requirement);

        // چرا اینجا context.Fail() صریح فراخوانی نمی‌شود: طبق رفتار
        // پیش‌فرض ASP.NET Core، اگر هیچ Handler ای Succeed را صدا نزند،
        // نتیجه خودکار Fail است — context.Fail() صریح فقط وقتی لازم است که
        // بخواهیم قطعاً و بدون امکان Override توسط Handler های دیگر رد شود؛
        // اینجا نیازی به آن سخت‌گیری نیست.

        return Task.CompletedTask;
    }
}