using Erp.Domain.Entities.Core;
using Microsoft.EntityFrameworkCore;

namespace Erp.Infrastructure.Persistence.Seed;

/// <summary>
/// همگام‌سازی (Sync) خودکار نقش‌های سیستمی (Admin) با تمام مجوزهای موجود در سیستم.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۲، بخش ۵ (نقش‌های سیستمی) و سند ۳ (ماژول انبار):</b></para>
/// <para><b>۱. چرا این Syncer لازم است (رفع Gap کشف‌شده در بررسی موازی این گفتگو):</b></para>
/// <list type="bullet">
/// <item>
/// <b>مشکل:</b> <see cref="RegisterTenantHandler"/> فقط یک‌بار، در لحظهٔ ثبت‌نام شرکت،
/// مجوزهای <b>موجود در همان لحظه</b> را به نقش Admin تخصیص می‌دهد.
/// </item>
/// <item>
/// <b>سناریو:</b> وقتی یک ماژول جدید (مثل Inventory) بعداً به پروژه اضافه و مجوزهایش
/// Seed می‌شود، شرکت‌هایی که <b>قبل</b> از آن ثبت‌نام کرده‌اند، هرگز خودکار این
/// مجوزهای جدید را نمی‌گیرند — این دقیقاً همان چیزی است که در تست خود این پروژه
/// (بعد از اضافه‌شدن ماژول انبار) رخ داد.
/// </item>
/// <item>
/// <b>راه‌حل:</b> این Syncer در زمان <b>Startup</b> برنامه (بعد از اجرای تمام Seederها)
/// اجرا می‌شود و اطمینان حاصل می‌کند که نقش‌های سیستمی (Admin) در تمام شرکت‌ها،
/// همیشه تمام مجوزهای موجود را دارند.
/// </item>
/// </list>
/// <para/>
/// <b>۲. رابطه با <see cref="RegisterTenantHandler"/> (مکمل، نه جایگزین):</b>
/// <list type="bullet">
/// <item><b>RegisterTenantHandler:</b> برای شرکت‌های <b>جدید</b> درست کار می‌کند
/// (چون در لحظهٔ ثبت‌نام، همه مجوزهای تا آن لحظه Seed‌شده را می‌گیرد).</item>
/// <item><b>SystemRolePermissionSyncer:</b> فقط شکاف شرکت‌های <b>موجود</b> را پر می‌کند
/// (مجوزهای جدید را به نقش‌های Admin شرکت‌های قدیمی اضافه می‌کند).</item>
/// <item>این دو مکانیزم <b>مکمل</b> هم هستند و هر دو برای عملکرد صحیح سیستم ضروری‌اند.</item>
/// </list>
/// <para/>
/// <b>۳. چرا فقط نقش‌های <c>IsSystemRole = true</c> (نه همه نقش‌ها)؟</b>
/// طبق سند ۲ (بخش ۵)، فقط نقش Admin باید همیشه دسترسی کامل داشته باشد.
/// نقش‌های دلخواه دیگر (که Admin خودش با مجوزهای انتخابی می‌سازد) نباید بی‌اجازه
/// مجوز جدید بگیرند — این خودش یک <b>ریسک امنیتی</b> بود که در طراحی اولیه
/// (همگام‌سازی همه نقش‌ها) وجود داشت و با محدود کردن به نقش‌های سیستمی برطرف شده است.
/// <para/>
/// <b>۴. چرا <see cref="IgnoreQueryFilters"/> اینجا لازم است؟</b>
/// این یک عملیات <b>سراسری سیستمی</b> است که باید نقش Admin <b>تمام</b> شرکت‌ها را
/// پوشش دهد، نه فقط شرکت کاربر جاری (که اینجا اصلاً کاربر لاگین‌شده‌ای وجود ندارد،
/// این کد در <b>Startup</b> برنامه اجرا می‌شود). بدون <c>IgnoreQueryFilters</c>،
/// فیلترهای Tenant (که به‌صورت خودکار روی <see cref="Role"/> و <see cref="RolePermission"/>
/// اعمال می‌شوند) مانع از دسترسی به نقش‌های شرکت‌های دیگر می‌شوند.
/// <para/>
/// <b>۵. ایمنی در برابر اجرای مجدد (Idempotency):</b>
/// این Syncer به‌گونه‌ای طراحی شده است که در هر بار اجرا (حتی اگر قبلاً اجرا شده باشد)
/// بدون خطا و بدون ایجاد رکورد تکراری، کار کند. این ویژگی حیاتی است، زیرا این Syncer
/// در زمان <b>Startup</b> برنامه (هر بار که برنامه اجرا می‌شود) اجرا می‌شود و نباید
/// باعث بروز خطا یا ایجاد دادهٔ تکراری شود.
/// </remarks>
public static class SystemRolePermissionSyncer
{
    /// <summary>
    /// همگام‌سازی مجوزهای نقش‌های سیستمی (Admin) با تمام مجوزهای موجود در دیتابیس.
    /// </summary>
    /// <param name="dbContext">کانتکست دیتابیس (لایهٔ Infrastructure).</param>
    /// <param name="cancellationToken">توکن لغو عملیات.</param>
    /// <remarks>
    /// <para><b>جریان اجرا (Flow):</b></para>
    /// <list type="number">
    /// <item>دریافت لیست تمام شناسه‌های مجوزهای موجود در دیتابیس
    /// (<see cref="Permission"/>).</item>
    /// <item>دریافت تمام نقش‌های سیستمی (<c>IsSystemRole = true</c>) از
    /// <b>تمام</b> شرکت‌ها (با <see cref="IgnoreQueryFilters"/> برای دور زدن
    /// فیلتر Tenant).</item>
    /// <item>برای هر نقش سیستمی:
    ///   <list type="bullet">
    ///   <li>دریافت شناسه‌های مجوزهای موجود برای آن نقش.</li>
    ///   <li>محاسبهٔ مجوزهای <b>گم‌شده</b> (تفاضل مجموعه‌ای).</li>
    ///   <li>برای هر مجوز گم‌شده، یک <see cref="RolePermission"/> جدید ایجاد و به DbContext اضافه کن.</li>
    ///   </list>
    /// </item>
    /// <item>در پایان، تمام تغییرات را یک‌جا ذخیره می‌کند (<see cref="DbContext.SaveChangesAsync"/>).</item>
    /// </list>
    /// <para/>
    /// <b>سناریوهای موفق (Success Scenarios):</b>
    /// <list type="bullet">
    /// <item><b>شرکت جدید:</b> نقش Admin قبلاً تمام مجوزها را دارد → هیچ تغییری ایجاد نمی‌شود.</item>
    /// <item><b>شرکت قدیمی با ماژول جدید:</b> مجوزهای ماژول جدید به نقش Admin اضافه می‌شود.</item>
    /// <item><b>اجرای مجدد (Idempotent):</b> هیچ تغییری ایجاد نمی‌شود (چون مجوزها از قبل وجود دارند).</item>
    /// </list>
    /// <para/>
    /// <b>سناریوهای خطا (Error Scenarios):</b>
    /// <list type="bullet">
    /// <item><b>قطع ارتباط با دیتابیس:</b> <see cref="DbUpdateException"/> یا <see cref="TimeoutException"/>
    /// پرتاب می‌شود که توسط لایهٔ بالاتر (مانند <see cref="GlobalExceptionHandler"/>) مدیریت می‌شود.</item>
    /// <item><b>نقض Unique Constraint:</b> اگر به‌دلایلی (مثلاً Race Condition) دو Syncer هم‌زمان
    /// اجرا شوند، یکی از آنها با <see cref="DbUpdateException"/> مواجه می‌شود که در این سطح
    /// مدیریت نمی‌شود و به لایهٔ بالاتر منتقل می‌گردد.</item>
    /// </list>
    /// <para/>
    /// <b>Edge Cases پوشش‌داده‌شده:</b>
    /// <list type="bullet">
    /// <item><b>بدون مجوز در سیستم:</b> لیست <c>allPermissionIds</c> خالی است → هیچ تغییری ایجاد نمی‌شود.</item>
    /// <item><b>بدون نقش سیستمی:</b> لیست <c>systemRoles</c> خالی است → هیچ تغییری ایجاد نمی‌شود.</item>
    /// <item><b>نقش Admin با تمام مجوزها:</b> <c>missingPermissionIds</c> خالی است → هیچ تغییری ایجاد نمی‌شود.</item>
    /// <item><b>اجرای هم‌زمان (Concurrency):</b> اگر دو نمونه از برنامه هم‌زمان این Syncer را اجرا کنند،
    /// یکی از آنها با خطای Unique Constraint مواجه می‌شود (که در سطح بالاتر مدیریت می‌شود).</item>
    /// <item><b>Tenantهای متعدد:</b> با <see cref="IgnoreQueryFilters"/>، نقش Admin تمام
    /// شرکت‌ها پوشش داده می‌شود (بدون نشت داده بین Tenantها).</item>
    /// </list>
    /// <para/>
    /// <b>وابستگی‌ها و امنیت:</b>
    /// <list type="bullet">
    /// <item><see cref="ErpDbContext"/>: دسترسی به داده‌ها.</item>
    /// <item><see cref="Permission"/>: موجودیت مجوزها.</item>
    /// <item><see cref="Role"/>: موجودیت نقش‌ها (با فیلتر <c>IsSystemRole</c>).</item>
    /// <item><see cref="RolePermission"/>: موجودیت ارتباط نقش-مجوز.</item>
    /// <item><b>امنیت:</b> این Syncer فقط در زمان Startup اجرا می‌شود و در معرض کاربران
    /// عادی قرار نمی‌گیرد. با محدود کردن به نقش‌های سیستمی، از تخصیص بی‌اجازه
    /// مجوز به نقش‌های دلخواه جلوگیری می‌شود.</item>
    /// </list>
    /// </remarks>
    public static async Task SyncAsync(ErpDbContext dbContext, CancellationToken cancellationToken = default)
    {
        // ================================================================
        // مرحله ۱: دریافت لیست تمام شناسه‌های مجوزهای موجود در سیستم
        // ================================================================
        // ⚠️ توجه: این کوئری هیچ فیلتر Tenant ندارد چون مجوزها (Permission)
        // موجودیت‌های سراسری (Global) هستند و به Tenant خاصی تعلق ندارند.
        // ================================================================
        var allPermissionIds = await dbContext.Permissions
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        // اگر هیچ مجوزی در سیستم وجود ندارد، کاری برای انجام نیست
        if (allPermissionIds.Count == 0)
            return;

        // ================================================================
        // مرحله ۲: دریافت تمام نقش‌های سیستمی از تمام شرکت‌ها
        // ================================================================
        // ⚠️ چرا IgnoreQueryFilters اینجا لازم است:
        // این یک عملیات سراسری سیستمی است که باید نقش Admin *تمام* شرکت‌ها
        // را پوشش دهد، نه فقط شرکت کاربر جاری (که اینجا اصلاً کاربر
        // لاگین‌شده‌ای وجود ندارد، این کد در Startup برنامه اجرا می‌شود).
        // بدون IgnoreQueryFilters، فیلترهای Tenant (که به‌صورت خودکار روی
        // Role اعمال می‌شوند) مانع از دسترسی به نقش‌های شرکت‌های دیگر می‌شوند.
        // ================================================================
        var systemRoles = await dbContext.Roles
            .IgnoreQueryFilters()
            .Where(r => r.IsSystemRole)
            .ToListAsync(cancellationToken);

        // اگر هیچ نقش سیستمی وجود ندارد (احتمالاً سیستم تازه راه‌اندازی شده)،
        // کاری برای انجام نیست
        if (systemRoles.Count == 0)
            return;

        // ================================================================
        // مرحله ۳: برای هر نقش سیستمی، مجوزهای گم‌شده را شناسایی و اضافه کن
        // ================================================================
        foreach (var role in systemRoles)
        {
            // ۳-۱: دریافت شناسه‌های مجوزهای موجود برای این نقش
            // ⚠️ توجه: از IgnoreQueryFilters استفاده می‌شود تا فیلتر Tenant
            // روی RolePermission (که از TenantEntity ارث‌بری می‌کند) دور زده شود
            var existingPermissionIds = await dbContext.RolePermissions
                .IgnoreQueryFilters()
                .Where(rp => rp.RoleId == role.Id)
                .Select(rp => rp.PermissionId)
                .ToListAsync(cancellationToken);

            // ۳-۲: محاسبهٔ مجوزهای گم‌شده (تفاضل مجموعه‌ای)
            // ================================================================
            // ⚠️ استفاده از Except (تفاضل مجموعه‌ای) به‌جای حلقه‌های دستی:
            // - کارایی بالاتر (در حافظه انجام می‌شود)
            // - کد خواناتر و قابل‌نگهداری‌تر
            // - از ایجاد حلقه‌های تو در تو جلوگیری می‌کند
            // ================================================================
            var missingPermissionIds = allPermissionIds.Except(existingPermissionIds);

            // ۳-۳: برای هر مجوز گم‌شده، یک RolePermission جدید ایجاد کن
            foreach (var permissionId in missingPermissionIds)
            {
                // استفاده از Factory Method برای ساخت RolePermission
                // این متد اعتبارسنجی‌های اولیه (RoleId و PermissionId معتبر باشند)
                // را انجام می‌دهد
                dbContext.RolePermissions.Add(
                    RolePermission.Create(role.Id, permissionId));
            }
        }

        // ================================================================
        // مرحله ۴: ذخیره‌سازی تمام تغییرات در دیتابیس
        // ================================================================
        // ⚠️ توجه: اگر هیچ مجوز گم‌شده‌ای وجود نداشته باشد، این فراخوانی
        // هیچ تغییری در دیتابیس ایجاد نمی‌کند (SaveChangesAsync بدون تغییر
        // هیچ عملیاتی انجام نمی‌دهد).
        // ================================================================
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}