using Erp.Domain.Common;

namespace Erp.Domain.Entities.Core;

/// <summary>
/// جدول واسط Many-to-Many بین User و Role.
/// </summary>
/// <remarks>
/// چرا یک کاربر باید بتواند چند نقش داشته باشد: در دنیای واقعی، یک نفر
/// می‌تواند هم‌زمان چند مسئولیت داشته باشد (مثلاً هم «اپراتور خط تولید» هم
/// «حسابدار جزئی» در یک شرکت کوچک) — این جدول این ترکیب را بدون محدودیت
/// ممکن می‌کند، بدون نیاز به تعریف یک نقش ترکیبی جدید برای هر حالت خاص.
/// </remarks>
public class UserRole : AuditableEntity
{
    public Guid UserId { get; private set; }
    public Guid RoleId { get; private set; }

    private UserRole() { }

    public static UserRole Create(Guid userId, Guid roleId)
    {
        return new UserRole
        {
            UserId = userId,
            RoleId = roleId,
            CreatedAt = DateTime.UtcNow
        };
    }
}