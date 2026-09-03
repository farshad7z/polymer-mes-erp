using Erp.Application.Common.Interfaces;
using Erp.Application.Common.Models;
using Erp.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Erp.Application.Features.Inventory.ProductCategories.CreateProductCategory;

/// <summary>
/// پردازشگر (Handler) برای <see cref="CreateProductCategoryCommand"/> که عملیات
/// ایجاد یک دسته‌بندی جدید برای محصولات را انجام می‌دهد.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۳ (دسته‌بندی کالاها) — نسخه‌ی اصلاح‌شده با مدیریت کامل هم‌زمانی:</b></para>
/// <para><b>سناریوی کامل این Handler:</b></para>
/// <list type="number">
/// <item>اعتبارسنجی یکتایی نام دسته‌بندی در سطح والد (ParentCategoryId) و Tenant</item>
/// <item>ساخت موجودیت <see cref="ProductCategory"/> با استفاده از Factory Method</item>
/// <item>ذخیره‌سازی در دیتابیس با محافظت در برابر Race Condition (TOCTOU)</item>
/// </list>
/// <para/>
/// <b>نکته‌ی کلیدی معماری (یکتایی نام در سطوح مختلف):</b>
/// طبق سند ۳، بخش ۳، نام دسته‌بندی‌ها در هر سطح از درخت (برای یک Parent مشخص)
/// باید یکتا باشد. یعنی ترکیب <c>(TenantId, ParentCategoryId, Name)</c> باید
/// منحصربه‌فرد باشد. این قانون با یک <see cref="UniqueConstraint"/> در دیتابیس
/// (که در اصلاحات پیشین در <see cref="ProductCategoryConfiguration"/> اضافه شده)
/// تضمین می‌شود.
/// <para/>
/// <b>مدیریت هم‌زمانی (Concurrency) و Race Condition (TOCTOU):</b>
/// <list type="bullet">
/// <item>
/// <b>چالش:</b> دو درخواست هم‌زمان با نام یکسان در یک سطح، هر دو از چک <c>AnyAsync</c>
/// عبور می‌کنند (چون هنوز هیچ‌کدام درج نشده)، هر دو تلاش به <see cref="SaveChangesAsync"/>
/// می‌زنند، و یکی از آنها با <see cref="DbUpdateException"/> خام (نقض
/// Unique Constraint) مواجه می‌شود.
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
/// <item>ایجاد یک دسته‌بندی سطح اول (والد null) مانند «مواد اولیه شیمیایی».</item>
/// <item>ایجاد یک زیردسته برای دسته‌بندی موجود مانند «پلی‌اتیلن» زیرمجموعه‌ی «مواد اولیه شیمیایی».</item>
/// <item>ایجاد چندین دسته‌بندی با نام‌های مشابه در سطوح مختلف (مثلاً «کیفیت بالا» در دو شاخه‌ی متفاوت).</item>
/// </list>
/// <para/>
/// <b>سناریوهای خطا (Error Scenarios):</b>
/// <list type="bullet">
/// <item><b>نام تکراری در همان سطح (تشخیص در AnyAsync):</b> دسته‌بندی با این نام
/// و ParentCategoryId یکسان قبلاً ثبت شده است.
/// پیام: «دسته‌بندی با این نام در همین سطح قبلاً ثبت شده است.»</item>
/// <item><b>نام تکراری در همان سطح (تشخیص در try-catch به‌دلیل Race Condition):</b>
/// دو درخواست هم‌زمان با نام یکسان ارسال شده‌اند. یکی موفق و دیگری با پیام
/// یکسان شکست می‌خورد. پیام: «دسته‌بندی با این نام در همین سطح قبلاً ثبت شده است.»</item>
/// <item><b>نام خالی:</b> توسط <see cref="ProductCategory.Create"/> با
/// <see cref="ArgumentException"/> بررسی می‌شود (که توسط <see cref="GlobalExceptionHandler"/>
/// مدیریت می‌شود).</item>
/// <item><b>ParentCategoryId نامعتبر:</b> در صورت وجود FK (که طبق اصلاحات پیشین
/// در <see cref="ProductCategoryConfiguration"/> اضافه شده است)، دیتابیس از
/// ارجاع به یک رکورد ناموجود جلوگیری می‌کند و یک <see cref="DbUpdateException"/>
/// پرتاب می‌شود.</item>
/// </list>
/// <para/>
/// <b>Edge Cases پوشش‌داده‌شده:</b>
/// <list type="bullet">
/// <item><b>هم‌زمانی (Concurrency):</b> دو درخواست هم‌زمان با نام یکسان در یک سطح —
/// یکی موفق و دیگری با پیام خطای تمیز شکست می‌خورد.</item>
/// <item><b>Tenant Isolation:</b> Global Query Filter به‌صورت خودکار روی
/// <see cref="ProductCategory"/> اعمال می‌شود، بنابراین کوئری <c>AnyAsync</c>
/// فقط دسته‌بندی‌های شرکت جاری را بررسی می‌کند.</item>
/// <item><b>ساختار درختی عمیق:</b> عمق درخت نامحدود است و با <c>ParentCategoryId</c>
/// قابل‌مدیریت می‌باشد.</item>
/// <item><b>ParentCategoryId = null:</b> برای دسته‌بندی‌های سطح اول کاملاً پذیرفته می‌شود.</item>
/// </list>
/// <para/>
/// <b>وابستگی‌ها و امنیت:</b>
/// <list type="bullet">
/// <item><see cref="IApplicationDbContext"/>: دسترسی به داده‌ها با رعایت Multi-Tenancy.</item>
/// <item><see cref="ProductCategory.Create"/>: Factory Method با اعتبارسنجی‌های Domain.</item>
/// <item><see cref="DbUpdateException"/>: مدیریت Race Condition و تبدیل خطای خام به پیام Business.</item>
/// <item><see cref="UniqueConstraint"/>: <c>UX_ProductCategories_TenantId_ParentCategoryId_Name</c>
/// در دیتابیس، آخرین و مطمئن‌ترین خط دفاعی است.</item>
/// </list>
/// <para/>
/// <b>مقایسه با CreateProductHandler:</b>
/// این Handler از همان الگوی مدیریت هم‌زمانی (TOCTOU) استفاده می‌کند که در
/// <see cref="CreateProductHandler"/> به‌کار رفته است، با این تفاوت که شرط یکتایی
/// در اینجا ترکیبی از <c>(TenantId, ParentCategoryId, Name)</c> است، در حالی که
/// در Product، ترکیب <c>(TenantId, Sku)</c> یکتایی را تضمین می‌کند.
/// </remarks>
public sealed class CreateProductCategoryHandler(
    IApplicationDbContext dbContext)
    : IRequestHandler<CreateProductCategoryCommand, Result<CreateProductCategoryResponse>>
{
    /// <summary>
    /// اجرای منطق ایجاد دسته‌بندی جدید.
    /// </summary>
    /// <param name="request">دستور (Command) حاوی اطلاعات دسته‌بندی جدید</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// در صورت موفقیت: <see cref="Result{T}.Success"/> با <see cref="CreateProductCategoryResponse"/>
    /// شامل شناسه و نام دسته‌بندی.
    /// در صورت شکست: <see cref="Result{T}.Failure"/> با پیام خطای مناسب.
    /// </returns>
    public async Task<Result<CreateProductCategoryResponse>> Handle(
        CreateProductCategoryCommand request,
        CancellationToken cancellationToken)
    {
        // ================================================================
        // مرحله ۱: اعتبارسنجی یکتایی نام در سطح (ParentCategoryId, Name)
        // ================================================================
        // ⚠️ توجه: Global Query Filter به‌صورت خودکار TenantId را اعمال می‌کند،
        // بنابراین این کوئری فقط دسته‌بندی‌های شرکت جاری را بررسی می‌کند.
        // این چک اولین خط دفاعی است و اکثر موارد تکراری را در شرایط عادی رد می‌کند.
        // شرط: نام باید در بین دسته‌بندی‌هایی که ParentCategoryId یکسان دارند، یکتا باشد.
        var duplicateExists = request.ParentCategoryId is null
            ? await dbContext.ProductCategories
                .AnyAsync(c => c.Name == request.Name && c.ParentCategoryId == null, cancellationToken)
            : await dbContext.ProductCategories
                .AnyAsync(c => c.Name == request.Name && c.ParentCategoryId == request.ParentCategoryId, cancellationToken);

        if (duplicateExists)
            return Result<CreateProductCategoryResponse>.Failure(
                "دسته‌بندی با این نام در همین سطح قبلاً ثبت شده است.");

        // ================================================================
        // مرحله ۲: ساخت موجودیت ProductCategory با استفاده از Factory Method
        // ================================================================
        // ⚠️ توجه: ProductCategory.Create اعتبارسنجی‌های زیر را انجام می‌دهد:
        // - نام (Name) نمی‌تواند خالی باشد.
        // - ParentCategoryId یک مقدار اختیاری است (می‌تواند null باشد).
        var category = ProductCategory.Create(request.Name, request.ParentCategoryId);

        // افزودن دسته‌بندی به DbContext (وضعیت Added)
        dbContext.ProductCategories.Add(category);

        // ================================================================
        // مرحله ۳: ذخیره‌سازی در دیتابیس با محافظت در برابر Race Condition
        // ================================================================
        try
        {
            // ذخیره‌سازی دسته‌بندی در دیتابیس
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // ================================================================
            // ⚠️ نقطه‌ی حیاتی (TOCTOU - Time-of-Check-to-Time-of-Use):
            // این دقیقاً پنجره‌ی نادر هم‌زمانی است که چک AnyAsync بالا نتوانست
            // بگیرد (دو درخواست هم‌زمان، هر دو AnyAsync را رد کردند).
            // Unique Constraint دیتابیس (UX_ProductCategories_TenantId_ParentCategoryId_Name)
            // این تلاش دوم را رد کرده — این Handler آن Exception خام را می‌گیرد
            // و به همان پیام تمیز Business تبدیل می‌کند که کاربر انتظارش را دارد.
            // ================================================================
            return Result<CreateProductCategoryResponse>.Failure(
                "دسته‌بندی با این نام در همین سطح قبلاً ثبت شده است.");
        }

        // ================================================================
        // مرحله ۴: بازگرداندن پاسخ موفقیت‌آمیز
        // ================================================================
        return Result<CreateProductCategoryResponse>.Success(
            new CreateProductCategoryResponse(category.Id, category.Name));
    }
}