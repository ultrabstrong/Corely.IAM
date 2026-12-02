using System.IdentityModel.Tokens.Jwt;
using System.Text.Json;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Processors;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Models;
using Microsoft.IdentityModel.Tokens;

namespace Corely.IAM.UnitTests.Security.Providers;

public class IdTokenProviderTests
{
    private const string ISSUER = "https://auth.example.com";
    private const string AUDIENCE = "app";

    private readonly ServiceFactory _serviceFactory = new();
    private readonly IIssuerKeyProcessor _issuerKeyProcessor;
    private readonly IdTokenProvider _provider;
    private readonly DateTime _authenticated = new(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);
    private readonly DateTime _expires = DateTime.UtcNow.AddHours(1);
    private readonly User _user = new()
    {
        Id = Guid.CreateVersion7(),
        Username = "alice",
        Email = "alice@example.com",
        EmailVerifiedUtc = DateTime.UtcNow,
    };

    public IdTokenProviderTests()
    {
        _issuerKeyProcessor = _serviceFactory.GetRequiredService<IIssuerKeyProcessor>();
        _provider = new(
            _issuerKeyProcessor,
            _serviceFactory.GetRequiredService<ISecurityProvider>(),
            TimeProvider.System
        );
    }

    private async Task<JwtSecurityToken> WriteAsync(string? nonce, params string[] scopes)
    {
        await _issuerKeyProcessor.RotateAsync();
        var token = await _provider.WriteAsync(
            new IdTokenSubject(_user, ISSUER, AUDIENCE, nonce, _authenticated, _expires, scopes)
        );
        return new JwtSecurityTokenHandler().ReadJwtToken(token);
    }

    private static string? Claim(JwtSecurityToken token, string type) =>
        token.Claims.FirstOrDefault(c => c.Type == type)?.Value;

    [Fact]
    public async Task Write_CarriesTheRequiredClaims()
    {
        var token = await WriteAsync("n-1", "openid");

        Assert.Equal(ISSUER, token.Issuer);
        Assert.Equal(AUDIENCE, Assert.Single(token.Audiences));
        Assert.Equal(_user.Id.ToString(), token.Subject);
        Assert.Equal(
            new DateTimeOffset(_authenticated).ToUnixTimeSeconds().ToString(),
            Claim(token, "auth_time")
        );
        Assert.NotNull(Claim(token, "iat"));
        Assert.Equal("n-1", Claim(token, "nonce"));
        Assert.Equal(_expires.ToString("s"), token.ValidTo.ToString("s"));
    }

    [Fact]
    public async Task Write_LeavesOutTheNonce_WhenNoneWasSent()
    {
        var token = await WriteAsync(null, "openid");

        Assert.Null(Claim(token, "nonce"));
    }

    [Fact]
    public async Task Write_AddsTheUsername_OnlyForTheProfileScope()
    {
        Assert.Null(Claim(await WriteAsync(null, "openid"), "preferred_username"));
        Assert.Equal(
            "alice",
            Claim(await WriteAsync(null, "openid", "profile"), "preferred_username")
        );
    }

    [Fact]
    public async Task Write_AddsTheEmail_OnlyForTheEmailScope()
    {
        var withoutEmail = await WriteAsync(null, "openid");
        var withEmail = await WriteAsync(null, "openid", "email");

        Assert.Null(Claim(withoutEmail, "email"));
        Assert.Equal("alice@example.com", Claim(withEmail, "email"));
        Assert.Equal("true", Claim(withEmail, "email_verified"));
    }

    [Fact]
    public async Task Write_CarriesNoAccountClaim()
    {
        var token = await WriteAsync(null, "openid", "profile", "email");

        Assert.DoesNotContain(token.Claims, c => c.Type.Contains("account"));
    }

    [Fact]
    public async Task Write_VerifiesAgainstThePublishedKeySet_AsAClientWould()
    {
        await _issuerKeyProcessor.RotateAsync();
        var token = await _provider.WriteAsync(
            new IdTokenSubject(_user, ISSUER, AUDIENCE, "n", _authenticated, _expires, ["openid"])
        );
        var set = new JsonWebKeySet(
            JsonSerializer.Serialize(await _issuerKeyProcessor.GetJsonWebKeySetAsync())
        );

        var validated = await new JwtSecurityTokenHandler().ValidateTokenAsync(
            token,
            new TokenValidationParameters
            {
                ValidIssuer = ISSUER,
                ValidAudience = AUDIENCE,
                IssuerSigningKeys = set.GetSigningKeys(),
            }
        );

        Assert.True(validated.IsValid, validated.Exception?.Message);
        Assert.Equal(
            AccountJsonWebKey.IssuerKeyIdFor(1),
            new JwtSecurityTokenHandler().ReadJwtToken(token).Header.Kid
        );
    }
}
