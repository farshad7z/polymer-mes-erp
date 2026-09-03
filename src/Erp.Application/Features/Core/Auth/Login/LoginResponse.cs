namespace Erp.Application.Features.Core.Auth.Login;

public sealed record LoginResponse(string AccessToken, string RefreshToken);