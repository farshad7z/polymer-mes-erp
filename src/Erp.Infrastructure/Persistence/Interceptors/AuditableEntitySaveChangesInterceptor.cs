using Erp.Application.Common.Interfaces;
using Erp.Domain.Common;
using Erp.Domain.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Text.Json;

namespace Erp.Infrastructure.Persistence.Interceptors;

/// <summary>
/// یک Interceptor سراسری که قبل از هر SaveChangesAsync، به‌طور خودکار:
/// ۱. فیلدهای Audit پایه (CreatedAt/CreatedByUserId/UpdatedAt/UpdatedByUserId) را پر می‌کند
/// ۲. برای Entity هایی که از TenantEntity ارث‌بری می‌کنند، TenantId را (اگر خالی است) پر می‌کند
/// ۳. یک رکورد AuditLog کامل برای هر تغییر (Create/Update/Delete) می‌سازد
/// </summary>
/// <remarks>
/// چرا این Interceptor لازم بود (رفع TODO باقی‌مانده از RegisterTenantHandler):
/// در Handler هایی که تا الان نوشتیم، مجبور بودیم دستی بنویسیم
/// `adminRole.TenantId = tenant.Id;` — این دقیقاً همان کاری است که طبق سند
/// ۲ (بخش ۸، مرحله ۶) باید خودکار انجام شود، نه تکراری در هر Handler.
/// اگر این تکرار دستی در ده‌ها Handler آینده (در ۱۴ ماژول پروژه) ادامه پیدا
/// می‌کرد، فراموشی آن در حتی یک‌جا یعنی یک رکورد با TenantId اشتباه —
/// دقیقاً همان ریسکی که این پروژه از ابتدا سعی در حذف کامل آن داشته است.
///
/// چرا این به‌عنوان یک EF Core Interceptor پیاده می‌شود (نه مثلاً کدی داخل
/// خود ErpDbContext.SaveChangesAsync): Interceptor یک مکانیزم رسمی و
/// تمیزتر EF Core برای این‌جور «قلاب‌های سراسری» است — جدا نگه‌داشتن این
/// منطق از خود DbContext، فایل DbContext را کوچک‌تر و متمرکزتر روی مسئولیت
/// اصلی‌اش (تعریف DbSet ها و Query Filter ها) نگه می‌دارد.
/// </remarks>
public sealed class AuditableEntitySaveChangesInterceptor(
    ITenantProvider tenantProvider,
    ICurrentUserService currentUserService
) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
            ApplyAuditInfoAndCollectLogs(eventData.Context);

        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
            ApplyAuditInfoAndCollectLogs(eventData.Context);

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    /// <summary>
    /// روی تمام Entity های در حال تغییر (قبل از ذخیره واقعی در دیتابیس)
    /// پیمایش می‌کند، فیلدهای Audit را پر می‌کند، و رکورد AuditLog متناظر
    /// را می‌سازد.
    /// </summary>
    private void ApplyAuditInfoAndCollectLogs(DbContext context)
    {
        var currentUserId = currentUserService.GetCurrentUserId();
        var now = DateTime.UtcNow;

        // چرا این لیست را جدا جمع می‌کنیم (نه مستقیم AuditLog اضافه می‌کنیم
        // در همان حلقه): چون در حال پیمایش ChangeTracker.Entries() هستیم؛
        // اگر همین وسط یک Entity جدید (AuditLog) به همان Context اضافه
        // کنیم، ممکن است مجموعه‌ای که در حال پیمایشش هستیم در میانه‌ی کار
        // تغییر کند (Collection Modified Exception) — پس ابتدا تمام
        // AuditLog های لازم را در یک لیست جمع می‌کنیم، بعد از پایان حلقه یک‌جا اضافه می‌کنیم.
        var auditLogsToAdd = new List<AuditLog>();

        foreach (var entry in context.ChangeTracker.Entries())
        {
            // چرا خود AuditLog از این پردازش مستثنا می‌شود: وگرنه ثبت یک
            // AuditLog، خودش باعث تلاش برای ساخت یک AuditLog برای همان
            // AuditLog می‌شد — یک حلقه‌ی بی‌نهایت منطقی.
            if (entry.Entity is AuditLog)
                continue;

            if (entry.Entity is TenantEntity tenantEntity && entry.State == EntityState.Added)
            {
                // چرا فقط «اگر خالی بود» پر می‌شود (نه همیشه Override):
                // بعضی Handler ها (مثل RegisterTenantHandler که یک Tenant
                // کاملاً جدید می‌سازد) ممکن است عمداً TenantId را دستی از
                // قبل ست کرده باشند (چون آن Tenant هنوز در دیتابیس ثبت
                // نشده که ITenantProvider بتواند آن را بشناسد)؛ این
                // Interceptor نباید آن مقدار درست و عمدی را با یک TenantId
                // خالی (از یک کاربر لاگین‌نشده) بی‌جهت جایگزین کند.
                if (tenantEntity.TenantId == Guid.Empty)
                    tenantEntity.TenantId = tenantProvider.GetCurrentTenantId();
            }

            if (entry.Entity is AuditableEntity auditableEntity)
            {
                switch (entry.State)
                {
                    case EntityState.Added:
                        auditableEntity.CreatedAt = now;
                        auditableEntity.CreatedByUserId = currentUserId;
                        auditLogsToAdd.Add(CreateAuditLog(entry, AuditAction.Create, currentUserId));
                        break;

                    case EntityState.Modified:
                        auditableEntity.UpdatedAt = now;
                        auditableEntity.UpdatedByUserId = currentUserId;

                        // چرا بین «حذف منطقی» و «ویرایش معمولی» تمایز
                        // می‌گذاریم: طبق سند ۲ (بخش ۵)، AuditLog باید دقیقاً
                        // نوع تغییر را ثبت کند؛ اگر IsDeleted در همین
                        // SaveChanges از false به true تغییر کرده، این یک
                        // «حذف منطقی» است، نه یک ویرایش عادی فیلدهای دیگر.
                        var isDeletedProperty = entry.Property(nameof(AuditableEntity.IsDeleted));
                        var action = isDeletedProperty.IsModified && auditableEntity.IsDeleted
                            ? AuditAction.Deactivate
                            : AuditAction.Update;

                        auditLogsToAdd.Add(CreateAuditLog(entry, action, currentUserId));
                        break;
                }
            }
        }

        foreach (var auditLog in auditLogsToAdd)
        {
            context.Add(auditLog);
        }
    }

    /// <summary>
    /// یک رکورد AuditLog کامل، شامل مقادیر قبل و بعد از تغییر، برای یک
    /// Entry مشخص می‌سازد.
    /// </summary>
    private AuditLog CreateAuditLog(EntityEntry entry, AuditAction action, Guid? currentUserId)
    {
        string? oldValuesJson = null;
        string? newValuesJson = null;

        if (action != AuditAction.Create)
        {
            // چرا فقط Property های واقعاً تغییرکرده (IsModified) در
            // OldValues/NewValues ثبت می‌شوند، نه کل رکورد: تا حجم داده در
            // این ستون‌های JSONB به‌جای «همه‌ی فیلدها همیشه»، فقط شامل
            // چیزی باشد که واقعاً برای این تغییر خاص مرتبط است — این هم
            // فضای دیتابیس را بهینه می‌کند هم خواندن AuditLog را برای
            // حسابرس انسانی مفیدتر می‌کند (فقط چیزهایی که واقعاً عوض شده
            // را می‌بیند، نه یک لیست طولانی از فیلدهای بدون تغییر).
            var oldValues = new Dictionary<string, object?>();
            var newValues = new Dictionary<string, object?>();

            foreach (var property in entry.Properties.Where(p => p.IsModified))
            {
                oldValues[property.Metadata.Name] = property.OriginalValue;
                newValues[property.Metadata.Name] = property.CurrentValue;
            }

            oldValuesJson = JsonSerializer.Serialize(oldValues);
            newValuesJson = JsonSerializer.Serialize(newValues);
        }
        else
        {
            // چرا در حالت Create فقط NewValues پر می‌شود (OldValues همیشه
            // null است): یک رکورد تازه‌ساخته‌شده منطقاً «قبل» ندارد.
            var newValues = entry.Properties.ToDictionary(p => p.Metadata.Name, p => p.CurrentValue);
            newValuesJson = JsonSerializer.Serialize(newValues);
        }

        // چرا EntityId اینجا از entry.Property("Id") خوانده می‌شود (نه
        // Cast مستقیم به AuditableEntity.Id): چون در لحظه‌ی Create، ممکن
        // است مقدار Id هنوز به‌طور کامل توسط EF Core ردیابی نشده باشد در
        // بعضی سناریوهای پیچیده‌ی Value Generation؛ خواندن مستقیم از
        // entry.Property مطمئن‌ترین راه است.
        var entityId = (Guid)entry.Property(nameof(AuditableEntity.Id)).CurrentValue!;

        return AuditLog.Create(
            userId: currentUserId,
            entityName: entry.Entity.GetType().Name,
            entityId: entityId,
            action: action,
            oldValuesJson: oldValuesJson,
            newValuesJson: newValuesJson);
    }
}