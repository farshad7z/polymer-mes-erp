namespace Erp.Application.Features.Core.Auth.RefreshTokenCommand;

public sealed record RefreshTokenResponse(string AccessToken, string RefreshToken);