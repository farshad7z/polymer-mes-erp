using Erp.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace Erp.Application.Common.Behaviors;

/// <summary>
/// Pipeline Behavior که Command/Queryهای علامت‌گذاری‌شده با <see cref="ITransactionalRequest"/>
/// را در یک تراکنش دیتابیسی واحد، با قابلیت Retry خودکار در صورت تعارض هم‌روندی، اجرا می‌کند.
/// </summary>
/// <typeparam name="TRequest">نوع درخواست (Command یا Query)</typeparam>
/// <typeparam name="TResponse">نوع پاسخ</typeparam>
/// <remarks>
/// <para><b>مطابق با سند ۲، بخش ۷ (مدیریت تراکنش‌ها) و سند ۷ (مدیریت خطاهای هم‌روندی):</b></para>
/// <para><b>۱. دلیل وجودی این Behavior:</b></para>
/// در سناریوهایی مانند <c>CreateUserHandler</c> که چندین <c>SaveChangesAsync</c>
/// پشت سر هم انجام می‌شود (ابتدا ایجاد User، سپس ایجاد UserRole)، به‌طور پیش‌فرض
/// هر <c>SaveChangesAsync</c> یک تراکنش جداگانه است. اگر مرحلهٔ دوم (مثلاً به‌خاطر
/// نقض Constraint) شکست بخورد، مرحلهٔ اول قبلاً کامیت شده و قابل‌بازگشت نیست.
/// این Behavior با قرار دادن کل Handler در یک تراکنش واحد، از بروز این حالت
/// ناسازگار (Inconsistent State) جلوگیری می‌کند.
/// <para/>
/// <para><b>۲. دلیل پیاده‌سازی به‌صورت Pipeline Behavior سراسری:</b></para>
/// مطابق با الگوی تکراری در پروژه (مانند <c>ValidationBehavior</c>،
/// <c>LicenseEnforcementBehavior</c> و <c>TransactionBehavior</c>)، این قابلیت
/// یک‌جا نوشته شده و با علامت‌گذاری <see cref="ITransactionalRequest"/> روی هر
/// Command/Query، به‌صورت خودکار اعمال می‌شود. این رویکرد از تکرار کد در هر
/// Handler جلوگیری می‌کند و اصل <b>تکرارپذیری (DRY)</b> را رعایت می‌نماید.
/// <para/>
/// <para><b>۳. دلیل استفاده از <see cref="IUnitOfWork"/> به‌جای <see cref="IApplicationDbContext"/>:</b></para>
/// طبق طراحی معماری (سند ۲، بخش ۵)، <see cref="IApplicationDbContext"/> یک
/// اینترفیس حداقلی است که صرفاً <c>DbSet</c>ها و <c>SaveChangesAsync</c> را
/// در معرض دید قرار می‌دهد و لایهٔ Application را از جزئیات EF Core دور نگه می‌دارد.
/// مدیریت تراکنش (شروع، کامیت، بازگشت) یک مسئولیت تخصصی‌تر است که به‌صورت
/// مجزا در <see cref="IUnitOfWork"/> تعریف شده است تا اصل <b>تفکیک مسئولیت‌ها (SRP)</b>
/// رعایت شود.
/// <para/>
/// <para><b>۴. مکانیزم Retry خودکار برای سطح ایزوله‌سازی <see cref="IsolationLevel.Serializable"/>:</b></para>
/// در سطح <c>Serializable</c>، پایگاه‌داده (به‌ویژه PostgreSQL) از مکانیزم
/// خوش‌بینانه (Optimistic Concurrency) استفاده می‌کند. اگر دو تراکنش هم‌روند
/// روی داده‌های مرتبط کار کنند، یکی از آنها با <see cref="DbUpdateException"/>
/// (که ریشه‌اش خطای <c>serialization_failure</c> پستگرس است) مواجه می‌شود.
/// این خطا نشان‌دهندهٔ تعارض موقتی است، نه خرابی دائمی؛ بنابراین تلاش مجدد
/// (با خواندن تازه‌ترین وضعیت داده) رفتار صحیح و موردانتظار است.
/// <para/>
/// <para><b>۵. دلیل استفاده از <see cref="DbUpdateException"/> به‌جای استثنای اختصاصی Npgsql:</b></para>
/// طبق اصل جداسازی لایه‌ها (سند ۱، بخش ۳)، لایهٔ <c>Erp.Application</c> نباید
/// وابستگی مستقیم به بستهٔ <c>Npgsql</c> (که باید در <c>Erp.Infrastructure</c>
/// باقی بماند) داشته باشد. <see cref="DbUpdateException"/> بخشی از
/// <c>Microsoft.EntityFrameworkCore</c> است که <c>Erp.Application</c> از
/// طریق <see cref="IApplicationDbContext"/> (که <c>DbSet</c>/<c>EntityEntry</c>
/// را افشا می‌کند) به آن دسترسی دارد. این تصمیم، وابستگی جدیدی ایجاد نمی‌کند.
/// هزینهٔ این رویکرد، کمی کاهش دقت است (هر <c>DbUpdateException</c> باعث Retry
/// می‌شود، نه فقط خطای ۴۰۰۰۱)، اما با توجه به اینکه Retry فقط برای سطح
/// <c>Serializable</c> و حداکثر ۳ بار انجام می‌شود، این هزینه قابل‌قبول است.
/// <para/>
/// <para><b>۶. دلیل پرتاب استثنا (نه بازگشت <see cref="Result.Failure"/>) پس از اتمام تلاش‌ها:</b></para>
/// تعارض هم‌روندی مکرر بعد از چند تلاش، یک خطای غیرمنتظره و نادر محسوب می‌شود
/// (نه یک خطای Business قابل‌پیش‌بینی مثل «موجودی کافی نیست»). این نوع خطا
/// توسط <c>GlobalExceptionHandler</c> (مطابق با سند ۷) مدیریت شده و پاسخ
/// ۵۰۰ استاندارد به کاربر بازگردانده می‌شود.
/// <para/>
/// <b>۷. سناریوهای استفاده:</b>
/// <list type="bullet">
/// <item><b>ثبت کالای جدید (<see cref="CreateProductCommand"/>):</b>
/// ایجاد Product و ProductUnitConversion پیش‌فرض باید در یک تراکنش انجام شود.</item>
/// <item><b>ثبت کاربر جدید (<see cref="CreateUserCommand"/>):</b>
/// ایجاد User و UserRole وابسته باید اتمیک باشد.</item>
/// <item><b>انتقال موجودی (<see cref="TransferStockCommand"/>):</b>
/// ثبت هم‌زمان TransferOut و TransferIn باید اتمیک باشد.</item>
/// <item><b>تنظیم دستی موجودی (<see cref="AdjustStockCommand"/>):</b>
/// با سطح ایزوله‌سازی Serializable برای جلوگیری از Race Condition.</item>
/// </list>
/// <para/>
/// <b>۸. Edge Cases پوشش‌داده‌شده:</b>
/// <list type="bullet">
/// <item><b>درخواست بدون <see cref="ITransactionalRequest"/>:</b>
/// Behavior بدون هیچ‌گونه دخالتی رد می‌شود (Performance بهینه).</item>
/// <item><b>تعارض هم‌روندی در سطح Serializable:</b>
/// تا ۳ بار تلاش مجدد با تراکنش جدید.</item>
/// <item><b>سایر استثناها (مانند نقض Constraint):</b>
/// بلافاصله بازگشت و پرتاب مجدد (بدون Retry).</item>
/// <item><b>خطا در مرحلهٔ Commit:</b>
/// بازگشت خودکار (با استفاده از <c>await using</c>) و پرتاب استثنا.</item>
/// </list>
/// </remarks>
public sealed class TransactionBehavior<TRequest, TResponse>(IUnitOfWork unitOfWork)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    /// <summary>
    /// حداکثر تعداد تلاش‌های مجدد در صورت تعارض هم‌روندی (Serialization Failure).
    /// </summary>
    private const int MaxAttempts = 3;

    /// <summary>
    /// اجرای پردازشگر (Handler) درون یک تراکنش دیتابیسی با سطح ایزوله‌سازی
    /// درخواستی و Retry خودکار در صورت تعارض هم‌روندی.
    /// </summary>
    /// <param name="request">درخواست جاری (Command یا Query)</param>
    /// <param name="next">نمایندهٔ اجرای مرحلهٔ بعدی Pipeline (Handler اصلی)</param>
    /// <param name="cancellationToken">توکن لغو عملیات</param>
    /// <returns>
    /// نتیجهٔ اجرای Handler که می‌تواند از نوع <see cref="Result"/>،
    /// <see cref="Result{T}"/> یا هر نوع دیگری باشد.
    /// </returns>
    /// <remarks>
    /// <para><b>جریان اجرا:</b></para>
    /// <list type="number">
    /// <item>بررسی اینکه آیا درخواست <see cref="ITransactionalRequest"/> است یا خیر.
    /// اگر نه، Behavior بدون دخالت، Handler را اجرا می‌کند.</item>
    /// <item>استخراج سطح ایزوله‌سازی درخواستی (پیش‌فرض: <see cref="IsolationLevel.ReadCommitted"/>).</item>
    /// <item>شروع یک حلقهٔ Retry با حداکثر <see cref="MaxAttempts"/> بار.</item>
    /// <item>شروع یک تراکنش جدید با سطح ایزوله‌سازی درخواستی.</item>
    /// <item>اجرای Handler اصلی (next).</item>
    /// <item>در صورت موفقیت: کامیت تراکنش و بازگشت پاسخ.</item>
    /// <item>در صورت بروز <see cref="DbUpdateException"/> در سطح Serializable
    /// و تعداد تلاش کمتر از حداکثر: بازگشت تراکنش و ادامهٔ حلقه (تلاش مجدد).</item>
    /// <item>در صورت بروز سایر استثناها: بازگشت تراکنش و پرتاب مجدد استثنا.</item>
    /// <item>اگر همهٔ تلاش‌ها ناموفق بود: پرتاب <see cref="InvalidOperationException"/>
    /// با پیام معنادار.</item>
    /// </list>
    /// <para/>
    /// <b>نکتهٔ مهم دربارهٔ <see cref="DbUpdateException"/>:</b>
    /// در سطح Serializable، PostgreSQL به‌جای قفل‌گذاری Pessimistic، از مکانیزم
    /// Optimistic استفاده می‌کند. خطای <c>serialization_failure</c> (کد ۴۰۰۰۱)
    /// نشان‌دهندهٔ این است که تراکنش جاری به‌دلیل تغییر داده توسط تراکنش دیگر،
    /// قابل‌اجرا نیست. تلاش مجدد با خواندن تازه‌ترین داده، راه‌حل استاندارد
    /// برای این سناریو است.
    /// </remarks>
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        // اگر درخواست ITransactionalRequest نیست، Behavior را نادیده بگیر
        // این کار باعث می‌شود کوئری‌های خواندنی (Query) که نیازی به تراکنش
        // ندارند، بدون هزینه‌ی اضافی اجرا شوند
        if (request is not ITransactionalRequest transactionalRequest)
            return await next();

        var isolationLevel = transactionalRequest.DesiredIsolationLevel;

        // حلقهٔ Retry برای مدیریت تعارضات هم‌روندی
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            // شروع یک تراکنش جدید با سطح ایزوله‌سازی درخواستی
            // await using تضمین می‌کند که در صورت بروز خطا، تراکنش به‌درستی Dispose شود
            await using var transaction = await unitOfWork.BeginTransactionAsync(isolationLevel, cancellationToken);

            try
            {
                // اجرای Handler اصلی (و سایر Behaviors قبلی در Pipeline)
                var response = await next();

                // اگر Handler با موفقیت اجرا شد، تراکنش را قطعی (Commit) کن
                // ⚠️ توجه: فقط در صورتی Commit می‌شود که Handler استثنا پرتاب نکرده باشد
                await transaction.CommitAsync(cancellationToken);

                return response;
            }
            catch (DbUpdateException) when (isolationLevel == IsolationLevel.Serializable && attempt < MaxAttempts)
            {
                // ============================================================
                // اینجا یعنی: تعارض هم‌روندی (Serialization Failure) رخ داده
                // و هنوز فرصت تلاش مجدد وجود دارد
                // ============================================================

                // بازگشت تراکنش (اگرچه await using این کار را ضمنی انجام می‌دهد،
                // برای صراحت و خوانایی کد به‌صورت صریح نوشته شده)
                await transaction.RollbackAsync(cancellationToken);

                // ادامهٔ حلقه = تلاش مجدد با یک تراکنش جدید و کاملاً تازه
                // ⚠️ Handler در تلاش بعدی، داده‌ها را از دیتابیس دوباره می‌خواند
                continue;
            }
            catch
            {
                // ============================================================
                // سایر استثناها (نقض Constraint، خطای شبکه، خطای منطقی و ...)
                // این خطاها موقتی نیستند و Retry کمکی نمی‌کند
                // ============================================================

                // بازگشت تراکنش
                await transaction.RollbackAsync(cancellationToken);

                // پرتاب مجدد استثنا برای مدیریت توسط GlobalExceptionHandler
                throw;
            }
        }

        // ================================================================
        // اگر همهٔ تلاش‌ها (MaxAttempts بار) ناموفق بود
        // این یعنی سیستم با ترافیک هم‌روندی سنگین مواجه است
        // ================================================================
        throw new InvalidOperationException(
            "عملیات به‌دلیل تعارض هم‌زمانی یا خطای دیگری، پس از چند تلاش ناموفق ماند. " +
            "اگر این خطا تکرار شد، ممکن است یک محدودیت داده‌ای (نه صرفاً هم‌زمانی) علت باشد.");
    }
}