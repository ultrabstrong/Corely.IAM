using Microsoft.AspNetCore.WebUtilities;

namespace Corely.IAM.Web.Security;

internal sealed record OAuthAuthorizeState(
    string ClientId,
    string RedirectUri,
    string? State,
    string CodeChallenge,
    List<string> Scopes,
    string? Nonce,
    bool RequireFreshSignIn,
    DateTime SealedUtc,
    bool RequireConsent = false
)
{
    public bool IsFreshSignIn(DateTime? sessionStartedUtc) => sessionStartedUtc >= SealedUtc;

    public string CodeRedirect(string code, string issuer) =>
        QueryHelpers.AddQueryString(
            RedirectUri,
            new Dictionary<string, string?>
            {
                ["code"] = code,
                ["state"] = State,
                ["iss"] = issuer,
            }.Where(p => p.Value is not null)
        );

    public string ErrorRedirect(string error, string description, string issuer) =>
        QueryHelpers.AddQueryString(
            RedirectUri,
            new Dictionary<string, string?>
            {
                ["error"] = error,
                ["error_description"] = description,
                ["state"] = State,
                ["iss"] = issuer,
            }.Where(p => p.Value is not null)
        );
}
