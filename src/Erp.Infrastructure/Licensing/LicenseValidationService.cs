using Erp.Application.Common.Interfaces;
using Erp.Domain.Entities.Core;
using Microsoft.EntityFrameworkCore;

namespace Erp.Infrastructure.Licensing;

/// <summary>
/// پیاده‌سازی ILicenseValidationService — طبق سند ۱۴، این کلاس دقیقاً پنج
/// گام مشخص را به ترتیب طی می‌کند.
/// </summary>
/// <remarks>
/// چرا این کلاس در Erp.Infrastructure است (نه Erp.Application، برخلاف
/// خود Interface): چون به LicenseTokenValidator وابسته است که خودش از یک
/// کتابخانه خارجی (System.IdentityModel.Tokens.Jwt) استفاده می‌کند —
/// طبق قانون رفرنس سند ۱ (بخش ۳)، هر چیزی که به یک کتابخانه‌ی خارجی خاص
/// وابسته باشد، در Infrastructure پیاده می‌شود، نه Application.
/// </remarks>
public sealed class LicenseValidationService(
    IApplicationDbContext dbContext,
    LicenseTokenValidator tokenValidator
) : ILicenseValidationService
{
    public async Task<LicenseApplicationResult> ApplyLicenseAsync(
        Guid tenantId, string rawLicenseToken, CancellationToken cancellationToken)
    {
        // --- گام ۱: اعتبارسنجی رمزنگاری‌شده‌ی توکن (امضا + ساختار) ---
        var payload = tokenValidator.TryValidate(rawLicenseToken, out var validationError);

        var installation = await dbContext.LicenseInstallations
            .FirstOrDefaultAsync(li => li.TenantId == tenantId, cancellationToken);

        // چرا این چک اینجا (قبل از بررسی payload) لازم است: اگر به هر
        // دلیلی (که نباید اتفاق بیفتد، چون RegisterTenantHandler همیشه آن
        // را می‌سازد) این شرکت LicenseInstallation نداشته باشد، باید
        // بلافاصله و با یک پیام واضح متوقف شویم، نه با یک NullReferenceException مبهم.
        if (installation is null)
        {
            return new LicenseApplicationResult(false, "اطلاعات نصب برای این شرکت یافت نشد.", null);
        }

        if (payload is null)
        {
            // چرا حتی تلاش ناموفق هم به‌عنوان LicenseGrant ثبت می‌شود (طبق
            // سند ۱۴، بخش ۴ — دلیل وجود LicenseGrantStatus.Rejected): این
            // یک سیگنال امنیتی است، نه فقط یک خطای گذرا؛ الگوی تکرار این
            // تلاش‌های ناموفق می‌تواند نشانه‌ی تلاش برای جعل لایسنس باشد.
            var rejectedGrant = LicenseGrant.CreateRejected(
                installation.Id, rawLicenseToken, validationError ?? "خطای نامشخص در اعتبارسنجی.");
            dbContext.LicenseGrants.Add(rejectedGrant);
            await dbContext.SaveChangesAsync(cancellationToken);

            return new LicenseApplicationResult(false, validationError, null);
        }

        // --- گام ۲: تطابق InstallationId (طبق سند ۱۴، بخش ۴ — چرا این چک حیاتی است) ---
        // این دقیقاً همان چیزی است که جلوی کپی‌کردن یک فایل لایسنس معتبر از
        // یک نصب به نصب دیگر را می‌گیرد — هر لایسنس فقط برای یک
        // Installation ID مشخص صادر شده و امضا شده است.
        if (!Guid.TryParse(payload.InstallationId, out var payloadInstallationId) ||
            payloadInstallationId != installation.Id)
        {
            var rejectedGrant = LicenseGrant.CreateRejected(
                installation.Id, rawLicenseToken, "این فایل لایسنس برای نصب دیگری صادر شده است.");
            dbContext.LicenseGrants.Add(rejectedGrant);
            await dbContext.SaveChangesAsync(cancellationToken);

            return new LicenseApplicationResult(
                false, "این فایل لایسنس برای این نصب معتبر نیست.", null);
        }

        // --- گام ۳: بررسی Monotonic Clock Anchor (طبق سند ۱۴، بخش ۶ — نسخه‌ی «Freeze») ---
        var clockAnchor = await dbContext.LicenseClockAnchors
            .FirstOrDefaultAsync(a => a.TenantId == tenantId, cancellationToken);

        if (clockAnchor is null)
        {
            return new LicenseApplicationResult(false, "لنگر ساعت برای این شرکت یافت نشد.", null);
        }

        // چرا Advance اینجا فراخوانی می‌شود (نه فقط در یک Background Job
        // جدا): هر تعامل کاربر با سیستم لایسنس (نه فقط اجرای اولیه برنامه)
        // فرصت خوبی است که وضعیت ساعت را تازه کنیم — طبق تصمیم «Freeze،
        // نه Tolerance»، این فراخوانی هرگز باعث قفل یا مجازات نمی‌شود، فقط
        // لنگر را (در صورت امکان) جلو می‌کشد.
        clockAnchor.Advance(DateTime.UtcNow);

        // --- گام ۴: چک انقضا با استفاده از زمان «موثر» (نه ساعت خام سیستم) ---
        // چرا EffectiveTimeForLicenseChecks (نه DateTime.UtcNow مستقیم):
        // طبق دلیل کامل توضیح‌داده‌شده در خود LicenseClockAnchor — این
        // مقدار تضمین می‌کند عقب‌کشیدن دستی ساعت هیچ فایده‌ای برای فرار از
        // انقضا ندارد.
        if (payload.ExpiresAtUtc < clockAnchor.EffectiveTimeForLicenseChecks)
        {
            var rejectedGrant = LicenseGrant.CreateRejected(
                installation.Id, rawLicenseToken, "این فایل لایسنس منقضی شده است.");
            dbContext.LicenseGrants.Add(rejectedGrant);
            await dbContext.SaveChangesAsync(cancellationToken);

            return new LicenseApplicationResult(false, "این فایل لایسنس منقضی شده است.", null);
        }

        // --- گام ۵: همه‌چیز معتبر بود — اعمال نهایی ---
        if (!Enum.TryParse<SubscriptionPlan>(payload.LicenseType, ignoreCase: true, out var validatedPlan))
        {
            return new LicenseApplicationResult(
                false, $"نوع پلن نامعتبر در فایل لایسنس: {payload.LicenseType}", null);
        }

        var appliedGrant = LicenseGrant.CreateApplied(
            installation.Id, rawLicenseToken, validatedPlan,
            payload.MaxMachines, payload.MaxUsers, payload.ExpiresAtUtc, payload.ExpiresAtUtc);
        dbContext.LicenseGrants.Add(appliedGrant);

        var tenant = await dbContext.Tenants
            .FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);

        // چرا این‌جا Tenant.ChangeSubscriptionPlan فراخوانی می‌شود (تنها
        // نقطه‌ی مجاز طبق کامنت خود آن متد): این دقیقاً همان قرارداد
        // معماری است که در سند ۱۴ و در خود Entity Tenant مستند شده بود.
        tenant!.ChangeSubscriptionPlan(validatedPlan);

        await dbContext.SaveChangesAsync(cancellationToken);

        return new LicenseApplicationResult(true, null, validatedPlan.ToString());
    }
}