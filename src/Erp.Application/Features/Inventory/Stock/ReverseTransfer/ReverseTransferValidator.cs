using FluentValidation;

namespace Erp.Application.Features.Inventory.Stock.ReverseTransfer;

/// <summary>
/// اعتبارسنجی (Validator) برای <see cref="ReverseTransferCommand"/> — تضمین
/// ورودی‌های معتبر قبل از ورود به Handler.
/// </summary>
/// <remarks>
/// <para><b>مطابق با سند ۳، بخش ۳ (Immutable Ledger) و تکمیل محدودیت شناخته‌شدهٔ لاگ #۱۷:</b></para>
/// <para><b>قوانین اعتبارسنجی (Validation Rules):</b></para>
/// <list type="bullet">
/// <item><b>AnyMovementIdFromTheTransferPair:</b> نباید <see cref="Guid.Empty"/> باشد.
/// این شناسه برای پیدا کردن تراکنش اصلی و جفت آن ضروری است.</item>
/// <item><b>Reason:</b> اختیاری است — در صورت وجود، حداکثر طول ۵۰۰ کاراکتر.</item>
/// </list>
/// <para/>
/// <b>چرا اعتبارسنجی‌های عمیق‌تر (مانند وجود تراکنش، دسترسی به انبارها) در اینجا انجام نمی‌شود؟</b>
/// این Validator صرفاً مسئول <b>اعتبارسنجی ساختاری (Structural Validation)</b> است.
/// اعتبارسنجی‌های Business مانند وجود تراکنش، دسترسی به انبار، کفایت موجودی و ...
/// در <see cref="ReverseTransferHandler"/> انجام می‌شوند، زیرا نیاز به کوئری روی دیتابیس دارند.
/// <para/>
/// <b>هماهنگی با Pipeline Behavior:</b>
/// این Validator توسط <c>ValidationBehavior</c> به‌صورت خودکار اجرا می‌شود.
/// در صورت بروز خطای اعتبارسنجی، یک <see cref="ValidationException"/> پرتاب می‌شود.
/// </remarks>
public sealed class ReverseTransferValidator : AbstractValidator<ReverseTransferCommand>
{
    public ReverseTransferValidator()
    {
        // ================================================================
        // قانون ۱: شناسهٔ تراکنش نباید خالی باشد
        // ================================================================
        RuleFor(x => x.AnyMovementIdFromTheTransferPair)
            .NotEmpty()
            .WithMessage("شناسهٔ تراکنش نمی‌تواند خالی باشد.");

        // ================================================================
        // قانون ۲: دلیل برگشت (اختیاری) — حداکثر ۵۰۰ کاراکتر
        // ================================================================
        RuleFor(x => x.Reason)
            .MaximumLength(500)
            .When(x => !string.IsNullOrEmpty(x.Reason))
            .WithMessage("دلیل برگشت نمی‌تواند بیش از ۵۰۰ کاراکتر باشد.");
    }
}