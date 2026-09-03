using Erp.Application.Common.Models;
using MediatR;

namespace Erp.Application.Features.Core.Auth.RefreshTokenCommand;

/// <summary>
/// درخواست صدور یک Access Token جدید با استفاده از یک Refresh Token معتبر
/// — بدون نیاز کاربر به وارد کردن دوباره‌ی رمز عبور.
/// </summary>
/// <remarks>سناریوی سرقت توکن (سند ۲، بخش ۵) در Handler این Command پیاده می‌شود.</remarks>
public sealed record RefreshTokenCommand(string RefreshTokenPlainText)
    : IRequest<Result<RefreshTokenResponse>>;