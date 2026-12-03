namespace Corely.IAM.Models;

public record RenewAuthTokenRequest(string RefreshToken, string? OAuthClientId = null);
