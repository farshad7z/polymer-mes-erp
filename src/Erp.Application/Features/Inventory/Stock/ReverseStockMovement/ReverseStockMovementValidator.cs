using FluentValidation;

namespace Erp.Application.Features.Inventory.Stock.ReverseStockMovement;

/// <summary>
/// اعتبارسنجی (Validator) برای <see cref="ReverseStockMovementCommand"/> — تضمین
/// ورودی‌های معتبر قبل از ورود به Handler.
/// </summary>
/// <remarks>
/// <para><b>مطابق با الگوی تثبیت‌شدهٔ پروژه و سند ۲، بخش ۶ (مدیریت خطاها و اعتبارسنجی):</b></para>
/// <para><b>۱. نقش Validator در معماری:</b></para>
/// این Validator بخشی از <b>Pipeline Behavior</b> است و قبل از رسیدن Command به Handler،
/// اعتبارسنجی‌های اولیه را انجام می‌دهد. این لایه از <see cref="FluentValidation"/>
/// برای اعتبارسنجی declarative و جداسازی منطق اعتبارسنجی از منطق Business استفاده می‌کند.
/// <para/>
/// <b>۲. قوانین اعتبارسنجی (Validation Rules):</b>
/// <list type="bullet">
/// <item><b>OriginalMovementId:</b> نباید <see cref="Guid.Empty"/> باشد.
/// این شناسه برای پیدا کردن تراکنش اصلی در دیتابیس ضروری است.</item>
/// </list>
/// <para/>
/// <b>۳. چرا اعتبارسنجی‌های عمیق‌تر در اینجا انجام نمی‌شود؟</b>
/// این Validator صرفاً مسئول <b>اعتبارسنجی ساختاری (Structural Validation)</b> است —
/// یعنی بررسی اینکه Command از نظر فرمت و داده‌های اولیه معتبر باشد. اعتبارسنجی‌های
/// Business مانند:
/// <list type="bullet">
/// <item>وجود تراکنش در دیتابیس</item>
/// <item>دسترسی کاربر به انبار</item>
/// <item>کفایت موجودی برای برگشت</item>
/// <item>جلوگیری از Reversal دوگانه</item>
/// <item>عدم برگشت یک تراکنش Reversal</item>
/// <item>عدم پشتیبانی از برگشت Transfer</item>
/// </list>
/// همگی در <see cref="ReverseStockMovementHandler"/> انجام می‌شوند، زیرا نیاز به کوئری
/// روی دیتابیس و بررسی وضعیت داده‌ها دارند.
/// <para/>
/// <b>۴. هماهنگی با Pipeline Behavior:</b>
/// این Validator توسط <c>ValidationBehavior</c> (که در <see cref="Erp.Application.Common.Behaviors"/>
/// تعریف شده است) به‌صورت خودکار اجرا می‌شود. در صورت بروز خطای اعتبارسنجی،
/// یک <see cref="ValidationException"/> پرتاب می‌شود که توسط <see cref="GlobalExceptionHandler"/>
/// (سند ۷) به پاسخ ۴۰۰ BadRequest تبدیل می‌شود.
/// <para/>
/// <b>۵. سناریوهای خطا پوشش‌داده‌شده توسط این Validator:</b>
/// <list type="bullet">
/// <item><b>شناسهٔ خالی (Guid.Empty):</b> اگر کاربر شناسهٔ نامعتبر (مثلاً <c>00000000-0000-0000-0000-000000000000</c>)
/// ارسال کند، این Validator آن را با پیام «شناسهٔ تراکنش نمی‌تواند خالی باشد.» رد می‌کند.</item>
/// </list>
/// <para/>
/// <b>۶. نکتهٔ امنیتی:</b>
/// اعتبارسنجی شناسهٔ خالی از ارسال درخواست‌های بی‌معنا به Handler جلوگیری می‌کند
/// و از ایجاد خطاهای غیرضروری در لایه‌های پایین‌تر (مانند DbContext) جلوگیری می‌نماید.
/// </remarks>
public sealed class ReverseStockMovementValidator : AbstractValidator<ReverseStockMovementCommand>
{
    /// <summary>
    /// سازندهٔ Validator — تعریف قوانین اعتبارسنجی برای <see cref="ReverseStockMovementCommand"/>.
    /// </summary>
    public ReverseStockMovementValidator()
    {
        // ================================================================
        // قانون: شناسهٔ تراکنش اصلی نباید خالی باشد
        // ================================================================
        // ⚠️ این قانون تضمین می‌کند که کاربر یک شناسهٔ معتبر (غیر از Guid.Empty)
        // برای پیدا کردن تراکنش اصلی ارسال کرده است.
        // 
        // اگر کاربر شناسهٔ خالی ارسال کند، عملیات با خطای اعتبارسنجی متوقف می‌شود
        // و به Handler نمی‌رسد.
        // ================================================================
        RuleFor(x => x.OriginalMovementId)
            .NotEmpty()
            .WithMessage("شناسهٔ تراکنش نمی‌تواند خالی باشد.");
    }
}