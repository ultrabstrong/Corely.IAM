using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Passkeys.Models.Extensions;

namespace Corely.IAM.UnitTests.Passkeys.Models;

public class PasskeyRelyingPartyTests
{
    private readonly PasskeyRelyingParty _relyingParty = new("example.com", "Example");

    [Theory]
    [InlineData("example.com")]
    [InlineData("app.example.com")]
    [InlineData("localhost")]
    public void IsValidId_AcceptsAHostName(string id) =>
        Assert.True(PasskeyRelyingParty.IsValidId(id));

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("example.com:443")]
    [InlineData("example.com/path")]
    [InlineData("Example.com")]
    [InlineData("-example.com")]
    [InlineData("example..com")]
    public void IsValidId_RefusesAnythingElse(string id) =>
        Assert.False(PasskeyRelyingParty.IsValidId(id));

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("https://example.com:8443", false)]
    [InlineData("https://example.com:80", false)]
    [InlineData("https://app.example.com", false)]
    [InlineData("http://example.com", false)]
    [InlineData("https://badexample.com", false)]
    [InlineData("https://example.com.evil.test", false)]
    [InlineData("https://example.com/path", false)]
    [InlineData("not a url", false)]
    public void AllowsOrigin_AcceptsOnlyTheExactDomainOverHttpsOnItsDefaultPort(
        string origin,
        bool allowed
    ) => Assert.Equal(allowed, _relyingParty.AllowsOrigin(origin));

    [Fact]
    public void AllowsOrigin_AcceptsPlainHttp_OnlyForLocalhost()
    {
        var local = new PasskeyRelyingParty("localhost", "Local");

        Assert.True(local.AllowsOrigin("http://localhost:5000"));
        Assert.True(local.AllowsOrigin("https://localhost:7100"));
    }

    [Fact]
    public void IdHash_IsTheSha256OfTheId() =>
        Assert.Equal(
            SHA256.HashData(Encoding.UTF8.GetBytes("example.com")),
            _relyingParty.IdHash()
        );
}
