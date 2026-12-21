namespace Corely.IAM.OAuthAuthorizationCodes.Models;

public record RedeemOAuthAuthorizationCodeResult(
    RedeemOAuthAuthorizationCodeResultCode ResultCode,
    string Message,
    string? AuthToken = null,
    string? RefreshToken = null,
    DateTime? RefreshExpiresUtc = null,
    string? IdToken = null,
    IReadOnlyList<string>? Scopes = null
)
{
    internal Guid? UserId { get; init; }
    internal int ReplacedSessions { get; init; }

    internal static RedeemOAuthAuthorizationCodeResult Failed(
        RedeemOAuthAuthorizationCodeResultCode resultCode,
        string message
    ) => new(resultCode, message);
}
