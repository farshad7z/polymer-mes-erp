using Erp.Application.Common.Behaviors;
using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Auth.RefreshTokenCommand;

/// <summary>
/// درخواست صدور یک Access Token جدید با استفاده از یک Refresh Token معتبر.
/// </summary>
/// <remarks>
/// <para><b>⚠️ نیاز به تراکنش اتمیک بین دو SaveChangesAsync:</b></para>
/// <para>
/// <c>RefreshTokenHandler</c> شامل دو <c>SaveChangesAsync</c> جداگانه است:
/// <list type="number">
/// <item>درج توکن Refresh جدید.</item>
/// <item>Revoke کردن توکن Refresh قدیمی با ارجاع به توکن جدید.</item>
/// </list>
/// </para>
/// <para>
/// بدون تراکنش، اگر <c>SaveChangesAsync</c> دوم به هر دلیلی شکست بخورد
/// (Deadlock، خطای اعتبارسنجی در سطح دیتابیس، قطع اتصال قبل از Commit)،
/// توکن اول <b>قبلاً Commit شده</b> و توکن قدیمی هنوز Revoke نشده —
/// نتیجه: دو توکن هم‌زمان معتبر می‌مانند، دقیقاً همان وضعیت ناسازگاری که
/// مکانیزم Rotation + Theft Detection قصد جلوگیری از آن را داشت.
/// </para>
/// <para>
/// با افزودن <see cref="ITransactionalRequest"/>، <c>TransactionBehavior</c>
/// به‌طور خودکار کل Handle را در یک تراکنش دیتابیسی می‌پیچد:
/// یا هر دو SaveChanges موفق می‌شوند، یا هیچ‌کدام.
/// </para>
/// <para/>
/// <b>⚠️ چرا IsolationLevel پیش‌فرض (ReadCommitted) کافی است:</b>
/// این Handler شامل Read-Modify-Write روی داده‌های مشترک نیست —
/// فقط درج و به‌روزرسانی رکوردهای مستقل توکن. پس Serializable
/// با هزینه‌ی بالاترش لازم نیست.
/// </remarks>
public sealed record RefreshTokenCommand(string RefreshTokenPlainText)
    : IRequest<Result<RefreshTokenResponse>>, ITransactionalRequest;