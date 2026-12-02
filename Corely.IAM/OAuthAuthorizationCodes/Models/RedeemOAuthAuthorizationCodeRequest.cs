namespace Corely.IAM.OAuthAuthorizationCodes.Models;

public record RedeemOAuthAuthorizationCodeRequest(
    string Code,
    string OAuthClientId,
    string RedirectUri,
    string CodeVerifier,
    string Issuer
);
