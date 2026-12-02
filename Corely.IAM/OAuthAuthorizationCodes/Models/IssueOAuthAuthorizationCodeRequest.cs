namespace Corely.IAM.OAuthAuthorizationCodes.Models;

public record IssueOAuthAuthorizationCodeRequest(
    string OAuthClientId,
    string RedirectUri,
    string CodeChallenge,
    IReadOnlyList<string> Scopes,
    string? Nonce
)
{
    public const int CLIENT_ID_MAX_LENGTH = 100;
    public const int REDIRECT_URI_MAX_LENGTH = 2000;
    public const int CODE_CHALLENGE_LENGTH = 43;
    public const int NONCE_MAX_LENGTH = 255;
    public const int SCOPE_MAX_LENGTH = 500;

    public const string OPENID_SCOPE = "openid";
    public const string PROFILE_SCOPE = "profile";
    public const string EMAIL_SCOPE = "email";
    public const string OFFLINE_ACCESS_SCOPE = "offline_access";

    public static IReadOnlyList<string> SupportedScopes { get; } =
    [OPENID_SCOPE, PROFILE_SCOPE, EMAIL_SCOPE, OFFLINE_ACCESS_SCOPE];

    internal string ScopeValue => string.Join(' ', Scopes);
}
