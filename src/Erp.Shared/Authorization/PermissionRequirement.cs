using Microsoft.AspNetCore.Authorization;

namespace Erp.Shared.Authorization;

/// <summary>
/// یک الزام Authorization که می‌گوید «کاربر باید دقیقاً این Permission Code
/// را داشته باشد».
/// </summary>
/// <remarks>
/// چرا این کلاس لازم است (بخش فنی الگوی RBAC سند ۲): ASP.NET Core به‌طور
/// پیش‌فرض فقط از Policy های از‌قبل‌تعریف‌شده و ثابت پشتیبانی می‌کند. ولی
/// طبق طراحی این پروژه، Permission Code ها (مثل "Inventory.Product.Create")
/// پویا هستند — صدها Permission در طول ۱۴ ماژول پروژه وجود دارد که همه‌شان
/// را نمی‌توان از قبل، یکی‌یکی، در Program.cs ثبت کرد. این کلاس (همراه با
/// PermissionPolicyProvider) این محدودیت را دور می‌زند: هر رشته‌ای که
/// به‌عنوان Policy Name استفاده شود، خودکار به یک PermissionRequirement با
/// همان کد تبدیل می‌شود.
/// </remarks>
public sealed class PermissionRequirement(string permissionCode) : IAuthorizationRequirement
{
    public string PermissionCode { get; } = permissionCode;
}