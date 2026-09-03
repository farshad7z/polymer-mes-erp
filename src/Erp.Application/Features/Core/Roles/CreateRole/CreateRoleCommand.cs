using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Roles.CreateRole;

/// <summary>
/// درخواست ساخت یک نقش دلخواه و جدید توسط Admin یک شرکت.
/// </summary>
/// <remarks>
/// سناریوی مرتبط (سند ۲، بخش ۵ — چرا نقش‌ها کاملاً پویا هستند): برخلاف
/// Permission ها که ثابت و در کد تعریف شده‌اند، هر Tenant می‌تواند هر تعداد
/// نقش دلخواه با هر نامی بسازد (مثلاً «مدیر تولید شیفت شب») — این Command
/// دقیقاً همان قابلیتی است که این پویایی را عملی می‌کند.
/// </remarks>
public sealed record CreateRoleCommand(string Name) : IRequest<Result<CreateRoleResponse>>;