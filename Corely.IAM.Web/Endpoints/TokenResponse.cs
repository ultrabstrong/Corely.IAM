using System.IdentityModel.Tokens.Jwt;
using System.Text.Json.Serialization;

namespace Corely.IAM.Web.Endpoints;

internal sealed record TokenResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("token_type")] string TokenType,
    [property: JsonPropertyName("expires_in")] long ExpiresIn,
    [property: JsonPropertyName("refresh_token")] string? RefreshToken,
    [property: JsonPropertyName("id_token")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? IdToken,
    [property: JsonPropertyName("scope")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? Scope
)
{
    public const string BEARER = "Bearer";

    internal static TokenResponse For(
        string accessToken,
        string? refreshToken,
        string? idToken,
        IReadOnlyList<string>? scopes,
        DateTime utcNow
    ) =>
        new(
            accessToken,
            BEARER,
            Math.Max(
                0,
                (long)
                    (
                        new JwtSecurityTokenHandler().ReadJwtToken(accessToken).ValidTo - utcNow
                    ).TotalSeconds
            ),
            refreshToken,
            idToken,
            scopes is { Count: > 0 } ? string.Join(' ', scopes) : null
        );
}
