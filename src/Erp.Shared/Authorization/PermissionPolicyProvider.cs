using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Erp.Shared.Authorization;

/// <summary>
/// یک Policy Provider سفارشی که هر رشته‌ی Policy Name را مستقیماً به‌عنوان
/// یک Permission Code تفسیر می‌کند — بدون نیاز به ثبت دستی هر Policy در
/// Program.cs.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۲، بخش ۸ (مدیریت Authorization) و سند ۳ (ماژول انبار):</b></para>
/// <para><b>۱. چرا این کلاس (نه AddAuthorization با AddPolicy تکراری برای هر Permission):</b></para>
/// روش معمول ASP.NET Core این است که در Program.cs، برای هر Policy یک بار
/// <c>options.AddPolicy("X", p => p.RequireClaim(...))</c> بنویسی. با صدها
/// Permission Code در ۱۴ ماژول این پروژه، این یعنی صدها خط تکراری در
/// Program.cs که هر بار یک ماژول جدید اضافه می‌شود باید به‌روزرسانی شود —
/// دقیقاً برخلاف اصل <b>「یک‌جا نوشته شود، همه‌جا خودکار اعمال شود»</b>
/// که در کل این پروژه (مثل ValidationBehavior) دنبال کرده‌ایم.
/// <para/>
/// این Provider، Policy Name را به‌صورت پویا (در زمان اجرا، نه از قبل ثبت‌شده)
/// به یک <see cref="PermissionRequirement"/> تبدیل می‌کند. به این ترتیب:
/// <list type="bullet">
/// <item>هر رشته‌ای که به‌عنوان Policy Name استفاده شود (مثلاً <c>"Inventory.Product.View"</c>)،
/// به‌صورت خودکار به یک الزام (Requirement) تبدیل می‌شود.</item>
/// <item>نیازی به ثبت دستی هر Policy در Program.cs نیست.</item>
/// <item>با اضافه‌شدن ماژول‌های جدید، کد Program.cs بدون تغییر باقی می‌ماند.</item>
/// </list>
/// <para/>
/// <b>۲. ساختار Fallback (بازگشت به Policyهای پیش‌فرض):</b>
/// <see cref="DefaultAuthorizationPolicyProvider"/> برای Policyهای استاندارد
/// و از‌قبل‌شناخته‌شده (مثل <c>"RequireAuthenticatedUser"</c> که ASP.NET Core
/// داخلی استفاده می‌کند) نگه داشته شده است. این کلاس فقط مسئولیت Policyهای
/// سفارشی (Permission Codeها) را برعهده می‌گیرد و بقیه را به Provider پیش‌فرض
/// واگذار می‌کند.
/// <para/>
/// <b>۳. هماهنگی با <see cref="PermissionAuthorizationHandler"/>:</b>
/// این Provider یک <see cref="PermissionRequirement"/> با همان Policy Name
/// می‌سازد و آن را به Pipeline Authorization تحویل می‌دهد. سپس
/// <see cref="PermissionAuthorizationHandler"/> این Requirement را بررسی کرده
/// و بر اساس Claimهای کاربر، تصمیم به قبول (Succeed) یا رد (Fail) می‌گیرد.
/// <para/>
/// <b>۴. رفع Nullability (تطابق با اینترفیس دات‌نت ۸/۹/۱۰):</b>
/// اینترفیس <see cref="IAuthorizationPolicyProvider"/> در دات‌نت جدید، نوع
/// بازگشتی <c>Task&lt;AuthorizationPolicy?&gt;</c> (با nullability) را مشخص کرده است.
/// پیاده‌سازی فعلی با <c>Task.FromResult&lt;AuthorizationPolicy?&gt;(policy.Build())</c>
/// این تطابق را برقرار می‌کند.
/// </remarks>
public sealed class PermissionPolicyProvider : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _fallbackPolicyProvider;

    /// <summary>
    /// سازندهٔ کلاس — دریافت تنظیمات Authorization از DI Container.
    /// </summary>
    /// <param name="options">تنظیمات Authorization (شامل Policyهای پیش‌فرض).</param>
    public PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    {
        // نگهداری یک نمونه از DefaultAuthorizationPolicyProvider برای Policyهای استاندارد
        // (مانند "RequireAuthenticatedUser" که ASP.NET Core داخلی استفاده می‌کند).
        // این کار باعث می‌شود Policyهای غیر از Permissionها به‌درستی کار کنند.
        _fallbackPolicyProvider = new DefaultAuthorizationPolicyProvider(options);
    }

    /// <summary>
    /// دریافت یک Policy سفارشی بر اساس نام (Policy Name).
    /// </summary>
    /// <param name="policyName">نام Policy که معمولاً یک Permission Code است
    /// (مانند <c>"Inventory.Product.View"</c>).</param>
    /// <returns>
    /// یک <see cref="AuthorizationPolicy"/> ساخته‌شده از یک
    /// <see cref="PermissionRequirement"/> با همان نام.
    /// </returns>
    /// <remarks>
    /// <para><b>جریان اجرا:</b></para>
    /// <list type="number">
    /// <item>یک <see cref="AuthorizationPolicyBuilder"/> جدید ساخته می‌شود.</item>
    /// <item>یک <see cref="PermissionRequirement"/> با همان <paramref name="policyName"/>
    /// به آن اضافه می‌شود.</item>
    /// <item>Policy ساخته شده (Build) و به‌عنوان <c>Task&lt;AuthorizationPolicy?&gt;</c>
    /// بازگردانده می‌شود.</item>
    /// </list>
    /// <para/>
    /// <b>نکتهٔ مهم:</b>
    /// این متد <b>هیچ‌گاه</b> <c>null</c> برنمی‌گرداند، زیرا هر Policy Name (حتی
    /// اگر معتبر نباشد) به یک <see cref="PermissionRequirement"/> تبدیل می‌شود.
    /// در صورت نیاز به اعتبارسنجی نام Policy، می‌توان این منطق را به‌روز کرد.
    /// </remarks>
    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        // ساخت یک Policy جدید با استفاده از AuthorizationPolicyBuilder
        var policy = new AuthorizationPolicyBuilder();

        // افزودن PermissionRequirement با همان نام Policy
        // این Requirement توسط PermissionAuthorizationHandler بررسی می‌شود
        policy.AddRequirements(new PermissionRequirement(policyName));

        // ساخت Policy و تبدیل به Task<AuthorizationPolicy?>
        // استفاده از Task.FromResult با مشخص کردن نوع nullable برای تطابق با اینترفیس
        return Task.FromResult<AuthorizationPolicy?>(policy.Build());
    }

    /// <summary>
    /// دریافت Policy پیش‌فرض سیستم — واگذار شده به <see cref="DefaultAuthorizationPolicyProvider"/>.
    /// </summary>
    /// <returns>Policy پیش‌فرض سیستم (معمولاً <c>null</c> یا یک Policy پایه).</returns>
    /// <remarks>
    /// این متد مستقیماً به Provider پیش‌فرض واگذار می‌شود تا Policyهای استاندارد
    /// (مانند <c>"RequireAuthenticatedUser"</c>) به‌درستی کار کنند.
    /// </remarks>
    public async Task<AuthorizationPolicy> GetDefaultPolicyAsync()
    {
        var policy = await _fallbackPolicyProvider.GetDefaultPolicyAsync();
        return policy ?? new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    }

    /// <summary>
    /// دریافت Policy Fallback (بازگشت) سیستم — واگذار شده به <see cref="DefaultAuthorizationPolicyProvider"/>.
    /// </summary>
    /// <returns>Policy Fallback سیستم (در صورت وجود).</returns>
    /// <remarks>
    /// این متد نیز مستقیماً به Provider پیش‌فرض واگذار می‌شود تا در صورت عدم وجود
    /// Policy خاص، رفتار پیش‌فرض سیستم اعمال شود.
    /// </remarks>
    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() =>
        _fallbackPolicyProvider.GetFallbackPolicyAsync();
}