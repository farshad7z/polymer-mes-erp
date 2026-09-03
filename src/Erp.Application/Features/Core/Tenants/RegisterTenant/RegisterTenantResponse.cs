namespace Erp.Application.Features.Core.Tenants.RegisterTenant;

/// <summary>
/// خروجی ثبت‌نام موفق — شامل توکن‌های ورود، تا کاربر بلافاصله بعد از
/// ثبت‌نام (بدون نیاز به لاگین جداگانه) وارد سیستم بماند.
/// </summary>
public sealed record RegisterTenantResponse(
    Guid TenantId,
    Guid AdminUserId,
    string AccessToken,
    string RefreshToken
);