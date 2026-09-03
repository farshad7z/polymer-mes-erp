using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Tenants.GetTenantListForLogin;

/// <summary>
/// درخواست فهرست حداقلی شرکت‌ها برای نمایش در صفحه‌ی انتخاب شرکت (پیش از Login).
/// </summary>
/// <remarks>
/// ⚠️ ملاحظه امنیتی (طبق بحث این گفتگو): این Query عمداً و صراحتاً باید از
/// یک Endpoint بدون Authorize فراخوانی شود (کاربر هنوز لاگین نکرده) —
/// دقیقاً به همین دلیل، خروجی این Query فقط شامل Id و CompanyName است، هیچ
/// اطلاعات دیگری (Subdomain، SubscriptionPlan، تعداد کاربر، ...) که بتواند
/// اطلاعات تجاری حساس شرکت‌های دیگر را افشا کند، برنمی‌گرداند.
/// </remarks>
public sealed record GetTenantListForLoginQuery : IRequest<Result<List<TenantOptionDto>>>;

public sealed record TenantOptionDto(Guid Id, string CompanyName);