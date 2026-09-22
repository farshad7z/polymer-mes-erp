using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;
using System.Data;

namespace Erp.Application.Features.Core.Users.CreateUser;

/// <summary>
/// درخواست ساخت یک کاربر جدید توسط Admin یک شرکت (نه Onboarding اولیه که
/// در RegisterTenantCommand مدیریت می‌شود).
/// </summary>
/// <remarks>
/// سناریوی مرتبط: بعد از ثبت‌نام اولیه شرکت (RegisterTenantCommand)، Admin
/// از پنل مدیریت کاربران، پرسنل بیشتری (اپراتور، حسابدار، ...) به سیستم
/// اضافه می‌کند — طبق سناریوی «Create» جدول عملیات مجاز Entity User (سند ۲).
/// دو درخواست هم‌زمان می‌توانستند هر دو شمارش قدیمی را ببینند و
/// هر دو از سقف مجاز عبور کنند (کلاسیک TOCTOU).
/// با <see cref="IsolationLevel.Serializable"/>، این چک اتمیک می‌شود
/// — دقیقاً همان الگویی که برای AdjustStock/TransferStock اعمال شد.
/// <para><b>⚠️ نکته:</b> این Command از قبل ITransactionalRequest داشت
/// (برای درج اتمیک User + UserRoles)، ولی IsolationLevel پیش‌فرض
/// ReadCommitted برای چک سقف کافی نبود.</para>
/// </remarks>
public sealed record CreateUserCommand(
    string Username,
    string Password,
    string FirstName,
    string LastName,
    string? Email,
    string? PersonnelCode,
    List<Guid> RoleIds
) : IRequest<Result<CreateUserResponse>>, ITransactionalRequest
{
    /// <summary>
    /// سقف کاربر لایسنس یک Read-Modify-Write است؛ دو درخواست هم‌زمان
    /// می‌توانستند هر دو شمارش قدیمی را ببینند و از سقف عبور کنند.
    /// </summary>
    public IsolationLevel DesiredIsolationLevel => IsolationLevel.Serializable;
}