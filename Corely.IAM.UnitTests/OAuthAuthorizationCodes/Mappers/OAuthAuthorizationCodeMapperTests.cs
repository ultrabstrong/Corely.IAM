using Corely.IAM.OAuthAuthorizationCodes.Entities;
using Corely.IAM.OAuthAuthorizationCodes.Mappers;
using Corely.IAM.OAuthAuthorizationCodes.Models;

namespace Corely.IAM.UnitTests.OAuthAuthorizationCodes.Mappers;

public class OAuthAuthorizationCodeMapperTests
{
    [Fact]
    public void ToEntity_CarriesTheRequestAndEveryBinding()
    {
        var request = new IssueOAuthAuthorizationCodeRequest(
            "app",
            "com.example.app:/callback",
            "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM",
            ["openid", "email"],
            "nonce"
        );
        var id = Guid.CreateVersion7();
        var userId = Guid.CreateVersion7();
        var accountId = Guid.CreateVersion7();
        var authenticated = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var expires = authenticated.AddSeconds(60);

        var entity = request.ToEntity(
            id,
            userId,
            accountId,
            "hash",
            "{\"browser\":\"Safari\"}",
            authenticated,
            expires
        );

        Assert.Equal(id, entity.Id);
        Assert.Equal(userId, entity.UserId);
        Assert.Equal(accountId, entity.AccountId);
        Assert.Equal("app", entity.OAuthClientId);
        Assert.Equal("com.example.app:/callback", entity.RedirectUri);
        Assert.Equal("hash", entity.CodeHash);
        Assert.Equal(request.CodeChallenge, entity.CodeChallenge);
        Assert.Equal("openid email", entity.Scope);
        Assert.Equal("nonce", entity.Nonce);
        Assert.Equal("{\"browser\":\"Safari\"}", entity.Device);
        Assert.Equal(authenticated, entity.AuthenticatedUtc);
        Assert.Equal(expires, entity.ExpiresUtc);
        Assert.Null(entity.RedeemedUtc);
        Assert.Null(entity.AuthTokenId);
    }

    [Theory]
    [InlineData("openid email", new[] { "openid", "email" })]
    [InlineData("", new string[0])]
    [InlineData("  openid   profile ", new[] { "openid", "profile" })]
    public void Scopes_SplitsTheStoredScope(string scope, string[] expected) =>
        Assert.Equal(expected, new OAuthAuthorizationCodeEntity { Scope = scope }.Scopes());
}
