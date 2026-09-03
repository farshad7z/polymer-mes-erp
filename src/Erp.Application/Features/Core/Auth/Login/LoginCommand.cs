using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Auth.Login;

/// <summary>
/// درخواست ورود — طبق تصمیم بازنگری‌شده این گفتگو، به‌جای تایپ Subdomain،
/// کاربر شرکت را از یک لیست انتخاب می‌کند و شناسه‌ی آن مستقیماً ارسال می‌شود.
/// </summary>
/// <remarks>
/// چرا Subdomain حذف شد (نه این‌که کنار TenantId نگه داشته شود): طبق
/// جریان جدید UX، کاربر دیگر چیزی تایپ نمی‌کند، فقط از یک Dropdown/لیست
/// انتخاب می‌کند — که طبیعتاً یک Id برمی‌گرداند، نه یک رشته‌ی متنی. فیلد
/// Subdomain همچنان روی خود Entity Tenant باقی می‌ماند (برای احتمال
/// استفاده‌ی آینده، مثل دامنه اختصاصی)، فقط دیگر در فرآیند Login استفاده نمی‌شود.
/// </remarks>
public sealed record LoginCommand(Guid TenantId, string Username, string Password)
    : IRequest<Result<LoginResponse>>;