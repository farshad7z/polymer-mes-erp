using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Tenants.RegisterTenant;

/// <summary>
/// درخواست ثبت‌نام یک شرکت جدید در پلتفرم.
/// </summary>
/// <remarks>
/// سناریوی این Slice (سند ۲، بخش ۶، سناریو ۱ — تکمیل‌شده با سند ۱۴): این
/// اولین Slice واقعی این پروژه است و همه‌ی زیرساخت پایه (Tenant، Licensing،
/// User، Role) را در یک تراکنش واحد می‌سازد — دقیقاً همان چیزی که در سند ۲
/// به‌عنوان «تا شرکت نیمه‌ساخته باقی نماند» توضیح داده شد.
/// </remarks>
public sealed record RegisterTenantCommand(
    string CompanyName,
    string Subdomain,
    string DefaultCurrencyCode,
    string AdminUsername,
    string AdminPassword,
    string AdminFirstName,
    string AdminLastName
) : IRequest<Result<RegisterTenantResponse>>, ITransactionalRequest;
