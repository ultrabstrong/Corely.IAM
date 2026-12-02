using System.IdentityModel.Tokens.Jwt;
using System.Text.Json;
using Corely.IAM.Web.Endpoints;

namespace Corely.IAM.Web.UnitTests.Endpoints;

public class TokenResponseTests
{
    private static readonly DateTime _now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static string AccessToken(DateTime expires) =>
        new JwtSecurityTokenHandler().WriteToken(
            new JwtSecurityToken(notBefore: _now.AddMinutes(-1), expires: expires)
        );

    [Fact]
    public void For_CountsSecondsUntilTheAccessTokenExpires()
    {
        var response = TokenResponse.For(AccessToken(_now.AddSeconds(3600)), "r", null, null, _now);

        Assert.Equal(3600, response.ExpiresIn);
        Assert.Equal(TokenResponse.BEARER, response.TokenType);
    }

    [Fact]
    public void For_NeverCountsBelowZero() =>
        Assert.Equal(
            0,
            TokenResponse.For(AccessToken(_now.AddSeconds(-5)), "r", null, null, _now).ExpiresIn
        );

    [Fact]
    public void Serializes_WithTheOAuthNames_LeavingOutWhatIsMissing()
    {
        var json = JsonSerializer.SerializeToElement(
            TokenResponse.For(AccessToken(_now.AddSeconds(60)), "refresh", null, null, _now)
        );

        Assert.Equal("refresh", json.GetProperty("refresh_token").GetString());
        Assert.Equal("Bearer", json.GetProperty("token_type").GetString());
        Assert.True(json.TryGetProperty("access_token", out _));
        Assert.True(json.TryGetProperty("expires_in", out _));
        Assert.False(json.TryGetProperty("id_token", out _));
        Assert.False(json.TryGetProperty("scope", out _));
    }

    [Fact]
    public void Serializes_TheIdTokenAndScopes_WhenThereAreSome()
    {
        var json = JsonSerializer.SerializeToElement(
            TokenResponse.For(
                AccessToken(_now.AddSeconds(60)),
                "r",
                "id-token",
                ["openid", "email"],
                _now
            )
        );

        Assert.Equal("id-token", json.GetProperty("id_token").GetString());
        Assert.Equal("openid email", json.GetProperty("scope").GetString());
    }
}
