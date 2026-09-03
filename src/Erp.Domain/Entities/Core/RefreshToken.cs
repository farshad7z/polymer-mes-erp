using Erp.Domain.Common;

namespace Erp.Domain.Entities.Core;

/// <summary>
/// یک توکن تمدید نشست (Refresh Token) که برای صدور Access Token جدید بدون
/// نیاز به لاگین مجدد استفاده می‌شود.
/// </summary>
/// <remarks>
/// چرا Rotation (نه استفاده مکرر از یک توکن ثابت): طبق سند ۲ (بخش ۵)، هر
/// بار یک Refresh Token استفاده می‌شود، باطل (Revoked) شده و یک توکن جدید
/// جایگزینش می‌شود. این زنجیره (از طریق ReplacedByTokenId) دقیقاً همان چیزی
/// است که تشخیص سرقت توکن را ممکن می‌کند:
///
/// سناریوی امنیتی (سند ۲، بخش ۵): اگر یک توکن که قبلاً IsRevoked=true شده
/// (یعنی طبق زنجیره باید مرده باشد) دوباره برای گرفتن Access Token جدید
/// استفاده شود، این یعنی یک نسخه‌ی قدیمی از توکن جایی (احتمالاً توسط یک
/// مهاجم) نگه‌داری و استفاده شده — نشانه‌ی روشن سرقت توکن. در این حالت،
/// Handler مربوطه باید تمام توکن‌های فعال این کاربر را باطل کند.
/// </remarks>
public class RefreshToken : AuditableEntity
{
    public Guid UserId { get; private set; }

    /// <summary>هش توکن، نه مقدار خام — همان اصل امنیتی PasswordHash.</summary>
    public string TokenHash { get; private set; } = default!;

    public DateTime ExpiresAt { get; private set; }
    public bool IsRevoked { get; private set; }

    /// <summary>
    /// اگر این توکن Rotate شده، شناسه‌ی توکن جایگزین — زنجیره‌ای که تشخیص
    /// سرقت (بالا) را ممکن می‌کند.
    /// </summary>
    public Guid? ReplacedByTokenId { get; private set; }

    private RefreshToken() { }

    public static RefreshToken Create(Guid userId, string tokenHash, DateTime expiresAt)
    {
        return new RefreshToken
        {
            UserId = userId,
            TokenHash = tokenHash,
            ExpiresAt = expiresAt,
            IsRevoked = false,
            CreatedAt = DateTime.UtcNow
        };
    }

    /// <param name="replacedByTokenId">
    /// شناسه توکن جدید جایگزین، اگر این باطل‌سازی به‌خاطر Rotation عادی است
    /// (نه یک Revoke دستی توسط Admin، که در آن صورت این مقدار null می‌ماند).
    /// </param>
    public void Revoke(Guid? replacedByTokenId = null)
    {
        IsRevoked = true;
        ReplacedByTokenId = replacedByTokenId;
        UpdatedAt = DateTime.UtcNow;
    }
}