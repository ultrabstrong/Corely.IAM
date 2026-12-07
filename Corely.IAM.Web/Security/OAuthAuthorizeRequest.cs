using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Web.Configuration;
using Microsoft.AspNetCore.Http;

namespace Corely.IAM.Web.Security;

internal sealed record OAuthAuthorizeRequest(
    string? ResponseType,
    string? ClientId,
    string? RedirectUri,
    string? State,
    string? CodeChallenge,
    string? CodeChallengeMethod,
    string? Scope,
    string? Nonce,
    string? Prompt,
    string? MaxAge = null,
    IReadOnlyList<string>? Repeated = null,
    string? RequestObjectParameter = null
)
{
    public const string CLIENT_ID_PARAMETER = "client_id";
    public const string REDIRECT_URI_PARAMETER = "redirect_uri";
    public const string REQUEST_PARAMETER = "request";
    public const string REQUEST_URI_PARAMETER = "request_uri";
    public const string RESPONSE_TYPE_CODE = "code";
    public const string CODE_CHALLENGE_METHOD_S256 = "S256";
    public const string PROMPT_NONE = "none";
    public const string PROMPT_LOGIN = "login";
    public const string PROMPT_SELECT_ACCOUNT = "select_account";
    public const string PROMPT_CREATE = "create";
    public const string PROMPT_CONSENT = "consent";
    public const int STATE_MAX_LENGTH = 1000;

    public static IReadOnlyList<string> SupportedPrompts { get; } =
    [PROMPT_NONE, PROMPT_LOGIN, PROMPT_SELECT_ACCOUNT, PROMPT_CREATE, PROMPT_CONSENT];

    public static OAuthAuthorizeRequest FromQuery(IQueryCollection query) =>
        new(
            Value(query, "response_type"),
            Value(query, CLIENT_ID_PARAMETER),
            Value(query, REDIRECT_URI_PARAMETER),
            Value(query, "state"),
            Value(query, "code_challenge"),
            Value(query, "code_challenge_method"),
            Value(query, "scope"),
            Value(query, "nonce"),
            Value(query, "prompt"),
            Value(query, "max_age"),
            [.. query.Where(p => p.Value.Count > 1).Select(p => p.Key)],
            new[] { REQUEST_PARAMETER, REQUEST_URI_PARAMETER }.FirstOrDefault(query.ContainsKey)
        );

    public IReadOnlyList<string> Scopes =>
        [
            .. Scope
                ?.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(IssueOAuthAuthorizationCodeRequest.SupportedScopes.Contains)
                ?? [],
        ];

    public int? MaxAgeSeconds => int.TryParse(MaxAge, out var seconds) ? seconds : null;

    public IReadOnlyList<string> Prompts =>
        Prompt?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];

    public OAuthAuthorizeFailure? Failure(OAuthNativeClient? client)
    {
        if (
            Repeated?.FirstOrDefault(p => p is CLIENT_ID_PARAMETER or REDIRECT_URI_PARAMETER) is
            { } repeatedTarget
        )
            return Refused($"The parameter {repeatedTarget} is repeated.");
        if (client is null)
            return Refused("The app is not registered with this site.");
        if (!client.Accepts(RedirectUri))
            return Refused("The app's return address is not registered with this site.");
        if (ResponseType != RESPONSE_TYPE_CODE)
            return Redirected(
                OAuthAuthorizeFailure.UNSUPPORTED_RESPONSE_TYPE,
                "Only the authorization code flow is supported"
            );
        if (Repeated?.FirstOrDefault() is { } repeated)
            return Redirected(
                OAuthAuthorizeFailure.INVALID_REQUEST,
                $"The parameter {repeated} is repeated"
            );
        if (RequestObjectParameter is not null)
            return Redirected(
                RequestObjectParameter == REQUEST_PARAMETER
                    ? OAuthAuthorizeFailure.REQUEST_NOT_SUPPORTED
                    : OAuthAuthorizeFailure.REQUEST_URI_NOT_SUPPORTED,
                $"The {RequestObjectParameter} parameter is not supported"
            );
        if (string.IsNullOrWhiteSpace(CodeChallenge))
            return Redirected(OAuthAuthorizeFailure.INVALID_REQUEST, "PKCE is required");
        if (CodeChallengeMethod != CODE_CHALLENGE_METHOD_S256)
            return Redirected(
                OAuthAuthorizeFailure.INVALID_REQUEST,
                "The code challenge method must be S256"
            );
        if (
            CodeChallenge.Length != IssueOAuthAuthorizationCodeRequest.CODE_CHALLENGE_LENGTH
            || !CodeChallenge.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
        )
            return Redirected(
                OAuthAuthorizeFailure.INVALID_REQUEST,
                "The code challenge must be a base64url SHA-256 hash"
            );
        if (MaxAge is not null && MaxAgeSeconds is not >= 0)
            return Redirected(
                OAuthAuthorizeFailure.INVALID_REQUEST,
                "The max_age must be a whole number of seconds"
            );
        if (Prompts.FirstOrDefault(p => !SupportedPrompts.Contains(p)) is { } unsupported)
            return Redirected(
                OAuthAuthorizeFailure.INVALID_REQUEST,
                $"The prompt {unsupported} is not supported"
            );
        if (Prompts.Contains(PROMPT_NONE) && Prompts.Count > 1)
            return Redirected(
                OAuthAuthorizeFailure.INVALID_REQUEST,
                "The prompt none cannot be combined with another"
            );
        if (Nonce?.Length > IssueOAuthAuthorizationCodeRequest.NONCE_MAX_LENGTH)
            return Redirected(OAuthAuthorizeFailure.INVALID_REQUEST, "The nonce is too long");
        if (State?.Length > STATE_MAX_LENGTH)
            return Refused("The state is too long.");
        return null;
    }

    public OAuthAuthorizeState ToState(DateTime sealedUtc, DateTime? sessionStartedUtc = null) =>
        new(
            ClientId!,
            RedirectUri!,
            State,
            CodeChallenge!,
            [.. Scopes],
            Nonce,
            Prompts.Contains(PROMPT_LOGIN)
                || (
                    MaxAgeSeconds is { } maxAge
                    && !(sessionStartedUtc >= sealedUtc.AddSeconds(-maxAge))
                ),
            sealedUtc,
            Prompts.Contains(PROMPT_CONSENT)
        );

    public string ErrorRedirect(OAuthAuthorizeFailure failure, string issuer) =>
        ToState(DateTime.MinValue).ErrorRedirect(failure.Error, failure.Description, issuer);

    private static string? Value(IQueryCollection query, string name) =>
        query.TryGetValue(name, out var values) && values.Count == 1 ? values[0] : null;

    private static OAuthAuthorizeFailure Refused(string description) =>
        new(OAuthAuthorizeFailure.INVALID_REQUEST, description, MayRedirect: false);

    private static OAuthAuthorizeFailure Redirected(string error, string description) =>
        new(error, description, MayRedirect: true);
}
