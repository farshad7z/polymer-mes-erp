using Erp.Domain.Common;

namespace Erp.Domain.Entities.Core;

/// <summary>
/// جدول واسط Many-to-Many بین Role و Permission.
/// </summary>
/// <remarks>
/// چرا این Entity وجود دارد (نه یک رابطه مستقیم ساده‌تر): این جدول دقیقاً
/// همان چیزی است که «دسترسی پویا و دلخواه» را طبق سند ۲ (بخش ۷) ممکن
/// می‌کند — هر ترکیب دلخواه از Role و Permission، بدون نیاز به تغییر Schema
/// برای هر ترکیب جدید، قابل تعریف است. مثلاً نقش «مدیر تولید» می‌تواند
/// همزمان Permission های `Production.Order.Create` و `Assets.Tag.Write`
/// را داشته باشد، بدون اینکه هیچ کدی مجبور به دانستن این ترکیب از قبل باشد.
/// </remarks>
public class RolePermission : AuditableEntity
{
    public Guid RoleId { get; private set; }
    public Guid PermissionId { get; private set; }

    private RolePermission() { }

    public static RolePermission Create(Guid roleId, Guid permissionId)
    {
        return new RolePermission
        {
            RoleId = roleId,
            PermissionId = permissionId,
            CreatedAt = DateTime.UtcNow
        };
    }
}