using Erp.Domain.Common;

namespace Erp.Domain.Entities.Core;

/// <summary>
/// یک قابلیت مشخص و از‌قبل‌تعریف‌شده در سیستم (مثل «Assets.Equipment.Manage»).
/// </summary>
/// <remarks>
/// چرا این Entity سراسری است (AuditableEntity، نه TenantEntity): بر خلاف
/// Role که کاملاً پویا و مختص هر شرکت است، Permission ها ثابت و از‌قبل در
/// کد پروژه تعریف شده‌اند — چون هر Permission باید متناظر با یک قابلیت
/// واقعی باشد که واقعاً در کد پیاده‌سازی شده (مثلاً یک Policy روی یک
/// Endpoint خاص با [Authorize(Policy = "Assets.Equipment.Manage")]).
///
/// این‌ها فقط برای نمایش در پنل مدیریت نقش (که Admin با آن‌ها Role های
/// دلخواه خودش را می‌سازد) به دیتابیس Seed می‌شوند — اگر یک Tenant بتواند
/// خودش Permission جدید بسازد، هیچ کدی پشت آن Permission وجود نخواهد داشت
/// و این دیگر Authorization معنادار نیست، فقط یک برچسب بی‌اثر است.
/// </remarks>
public class Permission : AuditableEntity
{
    /// <summary>
    /// کد ماشین‌خوان طبق قرارداد نام‌گذاری «{Module}.{Entity}.{Action}»
    /// (سند ۱). دقیقاً همین رشته در کد C# (مثلاً `[Authorize(Policy = ...)]`)
    /// استفاده می‌شود، پس هرگونه تغییر این مقدار باید هم‌زمان در کد هم اعمال شود.
    /// </summary>
    public string Code { get; private set; } = default!;

    /// <summary>گروه‌بندی در UI مدیریت نقش‌ها (مثلاً نمایش همه Permission های «Production» زیر یک تیتر جمع‌شده).</summary>
    public string Module { get; private set; } = default!;

    /// <summary>توضیح فارسی و قابل‌فهم برای Admin غیرفنی.</summary>
    public string Description { get; private set; } = default!;

    private Permission() { }

    public static Permission Create(string code, string module, string description)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("کد Permission نمی‌تواند خالی باشد.", nameof(code));

        return new Permission
        {
            Code = code,
            Module = module,
            Description = description,
            CreatedAt = DateTime.UtcNow
        };
    }
}