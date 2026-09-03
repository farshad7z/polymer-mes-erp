namespace Erp.Shared.Contracts.Roles;

/// <summary>
/// قراردادهای HTTP ماژول نقش‌ها — لایه‌ی مرزی بین Erp.Api و Erp.Web.
/// </summary>
/// <remarks>
/// چرا این‌ها جدا از DTO های داخلی Erp.Application (مثل RoleListItemDto) هستند
/// (طبق پیشنهاد درست ChatGPT، بخش «Entity → Application Model → Contract»):
/// DTO های Application برای ارتباط Handler↔Handler و منطق داخلی طراحی شده‌اند؛
/// اگر مستقیم به JSON کلاینت تبدیل شوند، هر تغییر داخلی (حتی بی‌ضرر) در
/// Application می‌تواند به‌طور ناخواسته Contract عمومی API را بشکند. این
/// لایه‌ی Contract، یک مرز پایدار و مستقل است — Erp.Application می‌تواند
/// آزادانه تغییر کند، تا وقتی Endpoint مسئول Mapping، همچنان همین Contract
/// را تولید کند.
///
/// چرا در Erp.Shared (نه یک پروژه جدید Erp.Contracts): طبق سند ۱ (بخش ۳)،
/// Erp.Shared دقیقاً برای همین نقش («Contract مشترک API/UI») تعریف شده بود؛
/// ساختن یک پروژه موازی دیگر با همان مسئولیت، فقط دوباره‌کاری بدون فایده
/// اضافه می‌کرد.
/// </remarks>
public sealed record RoleListItemResponse(Guid Id, string Name, bool IsSystemRole, int PermissionCount);

public sealed record CreateRoleRequest(string Name);
public sealed record CreateRoleResponse(Guid RoleId, string Name);

public sealed record PermissionModuleGroupResponse(string Module, List<PermissionItemResponse> Permissions);
public sealed record PermissionItemResponse(Guid Id, string Code, string Description);

/// <summary>
/// چرا RowVersion در این دو Contract وجود دارد (پاسخ به پیشنهاد #۱۰
/// ChatGPT درباره Concurrency): طبق سناریوی توضیح‌داده‌شده — کاربر A صفحه‌ی
/// دسترسی‌های نقش را باز می‌کند (RowVersion=5 دریافت می‌کند)، هم‌زمان کاربر
/// B دسترسی‌ها را تغییر و ذخیره می‌کند (RowVersion به ۶ می‌رود)، حالا اگر A
/// بدون اطلاع، تغییراتش را روی نسخه‌ی قدیمی (۵) ذخیره کند، تغییرات B باید
/// از بین نرود بلکه A باید با خطای «این نقش توسط شخص دیگری تغییر کرده» مواجه شود.
/// </summary>
public sealed record RolePermissionIdsResponse(List<Guid> PermissionIds, uint RowVersion);

public sealed record UpdateRolePermissionsRequest(List<Guid> PermissionIds, uint ExpectedRowVersion);