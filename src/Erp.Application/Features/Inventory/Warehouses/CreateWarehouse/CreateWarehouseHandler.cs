using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.Warehouses.CreateWarehouse;

/// <summary>
/// پردازشگر (Handler) برای <see cref="CreateWarehouseCommand"/> که عملیات
/// ایجاد یک انبار جدید را انجام می‌دهد.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۷.۱ (اصلاح‌شده — ایجاد انبار):</b></para>
/// <para><b>سناریوی کامل این Handler:</b></para>
/// <list type="number">
/// <item>اعتبارسنجی یکتایی کد انبار (Code) در سطح Tenant</item>
/// <item>ساخت موجودیت <see cref="Warehouse"/> با استفاده از Factory Method</item>
/// <item>ذخیره‌سازی در دیتابیس با محافظت در برابر Race Condition (TOCTOU)</item>
/// </list>
/// <para/>
/// <b>نکتهٔ کلیدی معماری (تفکیک مسئولیت):</b>
/// این Handler صرفاً مسئول ایجاد موجودیت <see cref="Warehouse"/> است.
/// اتصال دسترسی منابع (Resource Access) به کاربران خاص — که طبق سند ۲، بخش ۷
/// (مدیریت دسترسی سطح منبع) یک عملیات مجزا محسوب می‌شود — در یک Slice جداگانه
/// (مانند <c>GrantWarehouseAccessCommand</c>) در آینده پیاده‌سازی خواهد شد.
/// این تفکیک، اصل <b>Single Responsibility Principle (SRP)</b> را رعایت می‌کند
/// و از بزرگ‌شدن غیرضروری این Command جلوگیری می‌نماید.
/// <para/>
/// <b>مدیریت Race Condition روی Code (TOCTOU):</b>
/// <list type="bullet">
/// <item>
/// <b>چالش:</b> دو درخواست هم‌زمان با کد انبار یکسان، هر دو از چک <c>AnyAsync</c>
/// عبور می‌کنند (چون هنوز هیچ‌کدام درج نشده)، هر دو تلاش به <see cref="SaveChangesAsync"/>
/// می‌زنند، و یکی از آنها با <see cref="DbUpdateException"/> خام (نقض
/// <c>UX_Warehouses_TenantId_Code</c>) مواجه می‌شود.
/// </item>
/// <item>
/// <b>راه‌حل:</b> با یک <c>try-catch</c> ساده، این استثنای خام را به یک پیام
/// Business تمیز تبدیل می‌کنیم. این رویکرد سبک‌وزن است و نیازی به سطح ایزوله‌سازی
/// <c>Serializable</c> یا تراکنش‌های سنگین ندارد، زیرا این عملیات فقط یک
/// <c>Insert</c> تک‌مرحله‌ای است (نه Read-Modify-Write).
/// </item>
/// </list>
/// <para/>
/// <b>سناریوهای موفق (Success Scenarios):</b>
/// <list type="bullet">
/// <item>ایجاد یک انبار جدید با کد یکتا، نام و آدرس معتبر.</item>
/// <item>ایجاد انبار پیش‌فرض (با <c>IsDefault = true</c>) برای شرکت.</item>
/// <item>ایجاد انبار با آدرس اختیاری (در صورت نیاز).</item>
/// </list>
/// <para/>
/// <b>سناریوهای خطا (Error Scenarios):</b>
/// <list type="bullet">
/// <item><b>کد انبار تکراری (تشخیص در AnyAsync):</b> کد قبلاً در این شرکت ثبت شده است.
/// پیام: «این کد انبار قبلاً استفاده شده است.»</item>
/// <item><b>کد انبار تکراری (تشخیص در try-catch به‌دلیل Race Condition):</b>
/// دو درخواست هم‌زمان با کد یکسان ارسال شده‌اند. یکی موفق و دیگری با پیام
/// یکسان شکست می‌خورد. پیام: «این کد انبار قبلاً استفاده شده است.»</item>
/// <item><b>نام یا کد خالی:</b> توسط <see cref="Warehouse.Create"/> با
/// <see cref="ArgumentException"/> بررسی می‌شود (که توسط <see cref="GlobalExceptionHandler"/>
/// مدیریت می‌شود).</item>
/// </list>
/// <para/>
/// <b>Edge Cases پوشش‌داده‌شده:</b>
/// <list type="bullet">
/// <item><b>هم‌زمانی (Concurrency):</b> دو درخواست هم‌زمان با کد یکسان —
/// یکی موفق و دیگری با پیام خطای تمیز شکست می‌خورد.</item>
/// <item><b>Tenant Isolation:</b> Global Query Filter به‌صورت خودکار روی
/// <see cref="Warehouse"/> اعمال می‌شود، بنابراین کوئری <c>AnyAsync</c>
/// فقط کدهای انبار شرکت جاری را بررسی می‌کند.</item>
/// <item><b>IsDefault = true:</b> در صورت وجود انبار پیش‌فرض دیگر، این موضوع
/// در سطح Business (در صورت نیاز) باید در Handler سطح بالاتر مدیریت شود.
/// فعلاً دیتابیس محدودیتی برای یکتا بودن <c>IsDefault</c> ندارد.</item>
/// <item><b>آدرس خالی:</b> فیلد آدرس اختیاری است و <c>null</c> پذیرفته می‌شود.</item>
/// </list>
/// <para/>
/// <b>وابستگی‌ها و امنیت:</b>
/// <list type="bullet">
/// <item><see cref="IApplicationDbContext"/>: دسترسی به داده‌ها با رعایت Multi-Tenancy.</item>
/// <item><see cref="Warehouse.Create"/>: Factory Method با اعتبارسنجی‌های Domain.</item>
/// <item><see cref="DbUpdateException"/>: مدیریت Race Condition و تبدیل خطای خام به پیام Business.</item>
/// <item><see cref="UniqueConstraint"/>: <c>UX_Warehouses_TenantId_Code</c>
/// در دیتابیس، آخرین و مطمئن‌ترین خط دفاعی است.</item>
/// </list>
/// </remarks>
public sealed class CreateWarehouseHandler(
    IApplicationDbContext dbContext)
    : IRequestHandler<CreateWarehouseCommand, Result<CreateWarehouseResponse>>
{
    /// <summary>
    /// اجرای منطق ایجاد انبار جدید.
    /// </summary>
    /// <param name="request">دستور (Command) حاوی اطلاعات انبار جدید</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result{T}.Success"/> با <see cref="CreateWarehouseResponse"/>
    /// شامل شناسه و نام انبار.
    /// در صورت شکست: <see cref="Result{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    public async Task<Result<CreateWarehouseResponse>> Handle(
        CreateWarehouseCommand request,
        CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: اعتبارسنجی یکتایی کد انبار در سطح Tenant
        // ================================================================
        // ⚠️ توجه: Global Query Filter به‌صورت خودکار TenantId را اعمال می‌کند،
        // بنابراین این کوئری فقط کدهای انبار شرکت جاری را بررسی می‌کند.
        // این چک اولین خط دفاعی است و اکثر موارد تکراری را در شرایط عادی رد می‌کند.
        var codeTaken = await dbContext.Warehouses
            .AnyAsync(w => w.Code == request.Code, cancellationToken);

        if (codeTaken)
            return Result<CreateWarehouseResponse>.Failure("این کد انبار قبلاً استفاده شده است.");

        // ================================================================
        // مرحله ۲: ساخت موجودیت Warehouse با استفاده از Factory Method
        // ================================================================
        // ⚠️ توجه: Warehouse.Create اعتبارسنجی‌های زیر را انجام می‌دهد:
        // - نام (Name) نمی‌تواند خالی باشد.
        // - کد (Code) نمی‌تواند خالی باشد.
        // - IsDefault یک مقدار boolean است که پیش‌فرض false دارد.
        var warehouse = Warehouse.Create(
            name: request.Name,
            code: request.Code,
            address: request.Address,
            isDefault: request.IsDefault);

        // افزودن Warehouse به DbContext (وضعیت Added)
        dbContext.Warehouses.Add(warehouse);

        // ================================================================
        // مرحله ۳: ذخیره‌سازی در دیتابیس با محافظت در برابر Race Condition
        // ================================================================
        try
        {
            // ذخیره‌سازی انبار در دیتابیس
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // ================================================================
            // ⚠️ نقطه‌ی حیاتی (TOCTOU - Time-of-Check-to-Time-of-Use):
            // این دقیقاً پنجره‌ی نادر هم‌زمانی است که چک AnyAsync بالا نتوانست
            // بگیرد (دو درخواست هم‌زمان، هر دو AnyAsync را رد کردند).
            // Unique Constraint دیتابیس (UX_Warehouses_TenantId_Code) این تلاش دوم
            // را رد کرده — این Handler آن Exception خام را می‌گیرد و به همان
            // پیام تمیز Business تبدیل می‌کند که کاربر انتظارش را دارد.
            // ================================================================
            return Result<CreateWarehouseResponse>.Failure("این کد انبار قبلاً استفاده شده است.");
        }

        // ================================================================
        // مرحله ۴: بازگرداندن پاسخ موفقیت‌آمیز
        // ================================================================
        return Result<CreateWarehouseResponse>.Success(
            new CreateWarehouseResponse(warehouse.Id, warehouse.Name));
    }
}