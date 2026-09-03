using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Users.CreateUser;

/// <summary>
/// درخواست ساخت یک کاربر جدید توسط Admin یک شرکت (نه Onboarding اولیه که
/// در RegisterTenantCommand مدیریت می‌شود).
/// </summary>
/// <remarks>
/// سناریوی مرتبط: بعد از ثبت‌نام اولیه شرکت (RegisterTenantCommand)، Admin
/// از پنل مدیریت کاربران، پرسنل بیشتری (اپراتور، حسابدار، ...) به سیستم
/// اضافه می‌کند — طبق سناریوی «Create» جدول عملیات مجاز Entity User (سند ۲).
/// </remarks>
public sealed record CreateUserCommand(
    string Username,
    string Password,
    string FirstName,
    string LastName,
    string? Email,
    string? PersonnelCode,
    List<Guid> RoleIds
) : IRequest<Result<CreateUserResponse>>, ITransactionalRequest;