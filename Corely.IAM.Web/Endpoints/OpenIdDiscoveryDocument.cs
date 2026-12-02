using System.Text.Json.Serialization;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Security.Models;
using Corely.IAM.Web.Security;

namespace Corely.IAM.Web.Endpoints;

internal sealed record OpenIdDiscoveryDocument(
    [property: JsonPropertyName("issuer")] string Issuer,
    [property: JsonPropertyName("authorization_endpoint")] string AuthorizationEndpoint,
    [property: JsonPropertyName("token_endpoint")] string TokenEndpoint,
    [property: JsonPropertyName("userinfo_endpoint")] string UserInfoEndpoint,
    [property: JsonPropertyName("jwks_uri")] string JwksUri,
    [property: JsonPropertyName("response_types_supported")] IReadOnlyList<string> ResponseTypes,
    [property: JsonPropertyName("grant_types_supported")] IReadOnlyList<string> GrantTypes,
    [property: JsonPropertyName("code_challenge_methods_supported")]
        IReadOnlyList<string> CodeChallengeMethods,
    [property: JsonPropertyName("subject_types_supported")] IReadOnlyList<string> SubjectTypes,
    [property: JsonPropertyName("id_token_signing_alg_values_supported")]
        IReadOnlyList<string> IdTokenSigningAlgorithms,
    [property: JsonPropertyName("scopes_supported")] IReadOnlyList<string> Scopes,
    [property: JsonPropertyName("claims_supported")] IReadOnlyList<string> Claims,
    [property: JsonPropertyName("token_endpoint_auth_methods_supported")]
        IReadOnlyList<string> TokenEndpointAuthMethods,
    [property: JsonPropertyName("prompt_values_supported")] IReadOnlyList<string> PromptValues,
    [property: JsonPropertyName("authorization_response_iss_parameter_supported")]
        bool AuthorizationResponseIssParameter
)
{
    public const string PATH = "/.well-known/openid-configuration";
    public const string TOKEN_PATH = "/oauth/token";
    public const string USERINFO_PATH = "/oauth/userinfo";
    public const string JWKS_PATH = "/oauth/jwks";
    public const string AUTHORIZATION_CODE_GRANT = "authorization_code";
    public const string REFRESH_TOKEN_GRANT = "refresh_token";

    internal static OpenIdDiscoveryDocument For(string issuer)
    {
        var origin = issuer.TrimEnd('/');
        return new(
            issuer,
            origin + AppRoutes.Authorize,
            origin + TOKEN_PATH,
            origin + USERINFO_PATH,
            origin + JWKS_PATH,
            [OAuthAuthorizeRequest.RESPONSE_TYPE_CODE],
            [AUTHORIZATION_CODE_GRANT, REFRESH_TOKEN_GRANT],
            [OAuthAuthorizeRequest.CODE_CHALLENGE_METHOD_S256],
            ["public"],
            [AccountJsonWebKey.ALGORITHM_RS256],
            IssueOAuthAuthorizationCodeRequest.SupportedScopes,
            [
                "sub",
                "iss",
                "aud",
                "exp",
                "iat",
                "auth_time",
                "nonce",
                "preferred_username",
                "email",
                "email_verified",
            ],
            ["none"],
            OAuthAuthorizeRequest.SupportedPrompts,
            true
        );
    }
}
