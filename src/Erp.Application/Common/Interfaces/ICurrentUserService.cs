namespace Erp.Application.Common.Interfaces;

/// <summary>
/// مسئول استخراج شناسه کاربر لاگین‌شده‌ی فعلی از منبع امن (JWT).
/// </summary>
/// <remarks>
/// چرا این Interface جدا از ITenantProvider است (با اینکه هر دو از همان
/// JWT می‌خوانند): تفکیک مسئولیت — ITenantProvider فقط «کدام شرکت» را
/// می‌گوید (برای فیلتر چندمستأجری)، این یکی «کدام کاربر مشخص» را می‌گوید
/// (برای پر کردن خودکار CreatedByUserId/UpdatedByUserId). ممکن است در
/// آینده جاهایی فقط به یکی از این دو نیاز باشد، نه هر دو با هم.
/// </remarks>
public interface ICurrentUserService
{
    /// <summary>
    /// شناسه کاربر لاگین‌شده‌ی فعلی — Nullable چون بعضی درخواست‌ها (مثل
    /// خود Login/RegisterTenant، پیش از صدور توکن) هنوز کاربر شناخته‌شده‌ای ندارند.
    /// </summary>
    Guid? GetCurrentUserId();
}