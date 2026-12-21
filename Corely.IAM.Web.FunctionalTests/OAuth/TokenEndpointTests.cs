using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Corely.IAM.Security.Providers;
using Corely.IAM.Web.FunctionalTests.Infrastructure;
using Microsoft.IdentityModel.Tokens;

namespace Corely.IAM.Web.FunctionalTests.OAuth;

public class TokenEndpointTests : OAuthTestBase
{
    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument
            .Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .RootElement;

    [Fact]
    public async Task ACode_IsTradedForTokens_InTheOAuthShape()
    {
        var code = await CodeThroughSignInAsync();

        using var response = await RedeemAsync(code);
        var json = await JsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString());
        Assert.Equal("Bearer", json.GetProperty("token_type").GetString());
        Assert.True(json.GetProperty("expires_in").GetInt64() > 0);
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("access_token").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("refresh_token").GetString()));
        Assert.Equal("openid profile email", json.GetProperty("scope").GetString());
        Assert.False(json.TryGetProperty("resultCode", out _));

        var idToken = new JwtSecurityTokenHandler().ReadJwtToken(
            json.GetProperty("id_token").GetString()
        );
        Assert.Equal(ISSUER, idToken.Issuer);
        Assert.Equal(CLIENT_ID, idToken.Audiences.Single());
        Assert.Equal(OwnerUserId.ToString(), idToken.Subject);
    }

    private Task<HttpResponseMessage> RedeemOnDeviceAsync(string code, string deviceId) =>
        PostTokenAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = REDIRECT_URI,
                ["client_id"] = CLIENT_ID,
                ["code_verifier"] = VERIFIER,
                ["device_id"] = deviceId,
            }
        );

    private static async Task<string> DeviceIdClaimAsync(HttpResponseMessage response) =>
        new JwtSecurityTokenHandler()
            .ReadJwtToken((await JsonAsync(response)).GetProperty("access_token").GetString())
            .Claims.Single(c => c.Type == SessionTokenProvider.DEVICE_ID_CLAIM)
            .Value;

    [Fact]
    public async Task TheDeviceId_SentWithTheCode_NamesTheSession()
    {
        var code = await CodeThroughSignInAsync();

        using var response = await RedeemOnDeviceAsync(code, "phone-1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal($"oauth:{CLIENT_ID}:phone-1", await DeviceIdClaimAsync(response));
    }

    [Fact]
    public async Task AnEmptyDeviceId_IsTreatedAsOmitted()
    {
        var code = await CodeThroughSignInAsync();

        using var response = await RedeemOnDeviceAsync(code, "");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await DeviceIdClaimAsync(response)).StartsWith("oauth:"));
    }

    [Fact]
    public async Task AnInvalidDeviceId_IsAnInvalidRequest()
    {
        var code = await CodeThroughSignInAsync();

        using var response = await RedeemOnDeviceAsync(code, "phone 1");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "invalid_request",
            (await JsonAsync(response)).GetProperty("error").GetString()
        );
    }

    [Fact]
    public async Task ACodeUsedTwice_IsRefusedTheSecondTime()
    {
        var code = await CodeThroughSignInAsync();
        using (await RedeemAsync(code)) { }

        using var second = await RedeemAsync(code);

        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Equal("invalid_grant", (await JsonAsync(second)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task AWrongVerifier_IsRefused()
    {
        var code = await CodeThroughSignInAsync();

        using var response = await RedeemAsync(code, new string('x', 43));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_grant", (await JsonAsync(response)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task AnUnregisteredClient_IsRefusedAsInvalidClient()
    {
        using var response = await PostTokenAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = "x",
                ["redirect_uri"] = REDIRECT_URI,
                ["client_id"] = "not-registered",
                ["code_verifier"] = VERIFIER,
            }
        );

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(
            "invalid_client",
            (await JsonAsync(response)).GetProperty("error").GetString()
        );
    }

    [Fact]
    public async Task AnUnsupportedGrant_IsRefused()
    {
        using var response = await PostTokenAsync(
            new Dictionary<string, string> { ["grant_type"] = "password" }
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "unsupported_grant_type",
            (await JsonAsync(response)).GetProperty("error").GetString()
        );
    }

    [Fact]
    public async Task ARequestThatIsNotAForm_IsRefused()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/token")
        {
            Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json"),
        };

        using var response = await Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "invalid_request",
            (await JsonAsync(response)).GetProperty("error").GetString()
        );
    }

    [Fact]
    public async Task TheRefreshGrant_RenewsTheSession()
    {
        var code = await CodeThroughSignInAsync();
        using var redeemed = await RedeemAsync(code);
        var refreshToken = (await JsonAsync(redeemed)).GetProperty("refresh_token").GetString()!;
        Clock.AdvanceSeconds(60);

        using var renewed = await PostTokenAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = refreshToken,
                ["client_id"] = CLIENT_ID,
            }
        );
        var json = await JsonAsync(renewed);

        Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
        Assert.NotEqual(refreshToken, json.GetProperty("refresh_token").GetString());
        Assert.False(json.TryGetProperty("id_token", out _));
    }

    [Fact]
    public async Task ASpentRefreshToken_IsRefusedAsInvalidGrant()
    {
        using var response = await PostTokenAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = "not-a-refresh-token",
                ["client_id"] = CLIENT_ID,
            }
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_grant", (await JsonAsync(response)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task TheRefreshGrant_IsRefused_WithoutARegisteredClient()
    {
        var code = await CodeThroughSignInAsync();
        using var redeemed = await RedeemAsync(code);
        var refreshToken = (await JsonAsync(redeemed)).GetProperty("refresh_token").GetString()!;

        using var response = await PostTokenAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = refreshToken,
            }
        );

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(
            "invalid_client",
            (await JsonAsync(response)).GetProperty("error").GetString()
        );
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task TheAccessToken_WorksAsABearerToken(string method)
    {
        var code = await CodeThroughSignInAsync();
        using var redeemed = await RedeemAsync(code);
        var accessToken = (await JsonAsync(redeemed)).GetProperty("access_token").GetString();
        using var app = CreateClientWith(new Dictionary<string, string>());
        using var request = new HttpRequestMessage(new HttpMethod(method), "/oauth/userinfo");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await app.SendAsync(request);
        var json = await JsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(OwnerUserId.ToString(), json.GetProperty("sub").GetString());
        Assert.Equal(SeedData.OwnerEmail, json.GetProperty("email").GetString());
    }

    [Fact]
    public async Task UserInfo_RefusesARequestWithoutABearerToken()
    {
        await SignInSuccessfullyAsync();

        using var response = await Client.GetAsync("/oauth/userinfo");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.StartsWith("Bearer", response.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task TheKeySet_VerifiesTheIdToken()
    {
        var code = await CodeThroughSignInAsync();
        using var redeemed = await RedeemAsync(code);
        var idToken = (await JsonAsync(redeemed)).GetProperty("id_token").GetString();

        using var jwks = await Client.GetAsync("/oauth/jwks");
        var set = new JsonWebKeySet(
            await jwks.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)
        );
        var validated = await new JwtSecurityTokenHandler().ValidateTokenAsync(
            idToken,
            new TokenValidationParameters
            {
                ValidIssuer = ISSUER,
                ValidAudience = CLIENT_ID,
                IssuerSigningKeys = set.GetSigningKeys(),
                ValidateLifetime = false,
            }
        );

        Assert.Equal("application/jwk-set+json", jwks.Content.Headers.ContentType!.MediaType);
        Assert.True(validated.IsValid, validated.Exception?.Message);
    }

    [Fact]
    public async Task Discovery_IsServed_WithTheIssuer()
    {
        using var response = await Client.GetAsync("/.well-known/openid-configuration");
        var json = await JsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ISSUER, json.GetProperty("issuer").GetString());
        Assert.Equal($"{ISSUER}/oauth/token", json.GetProperty("token_endpoint").GetString());
    }
}
