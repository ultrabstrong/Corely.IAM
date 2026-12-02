using Corely.IAM.OAuthAuthorizationCodes.Models;

namespace Corely.IAM.UnitTests.OAuthAuthorizationCodes.Models;

public class OAuthAuthorizationCodeTests
{
    [Fact]
    public void ToString_ThenTryParse_RoundTrips()
    {
        var code = new OAuthAuthorizationCode(Guid.CreateVersion7(), "secret-value");

        Assert.True(OAuthAuthorizationCode.TryParse(code.ToString(), out var parsed));
        Assert.Equal(code, parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("no-separator")]
    [InlineData("not-a-guid.secret")]
    [InlineData("0196a1b2c3d4e5f60718293a4b5c6d7e.")]
    public void TryParse_RefusesAMalformedCode(string? code) =>
        Assert.False(OAuthAuthorizationCode.TryParse(code, out _));

    [Fact]
    public void TryParse_KeepsDotsInsideTheSecret()
    {
        var id = Guid.CreateVersion7();

        Assert.True(OAuthAuthorizationCode.TryParse($"{id:N}.a.b", out var parsed));
        Assert.Equal("a.b", parsed.Secret);
    }
}
