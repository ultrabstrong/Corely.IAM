using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Passkeys.Models.Extensions;

namespace Corely.IAM.UnitTests.Passkeys.Models;

public class ClientDataTests
{
    private readonly PasskeyRelyingParty _relyingParty = new("example.com", "Example");

    [Fact]
    public void Parse_ReadsTheFields_AndKeepsTheBytes()
    {
        var json = FakeAuthenticator.ClientDataJson("webauthn.get", "abc", "https://example.com");

        var clientData = ClientData.Parse(json)!;

        Assert.Equal("webauthn.get", clientData.Type);
        Assert.Equal("abc", clientData.Challenge);
        Assert.Equal("https://example.com", clientData.Origin);
        Assert.False(clientData.CrossOrigin);
        Assert.Equal(Base64Url.DecodeFromChars(json), clientData.Bytes);
    }

    [Theory]
    [InlineData("not base64url!")]
    [InlineData("bm90IGpzb24")]
    [InlineData("eyJ0eXBlIjoxfQ")]
    public void Parse_ReturnsNull_ForAnythingElse(string value) =>
        Assert.Null(ClientData.Parse(value));

    [Fact]
    public void Matches_ChecksTypeChallengeOriginAndCrossOrigin()
    {
        var clientData = ClientData.Parse(
            FakeAuthenticator.ClientDataJson("webauthn.get", "abc", "https://example.com")
        )!;

        Assert.True(clientData.Matches(ClientData.GET_TYPE, "abc", _relyingParty));
        Assert.False(clientData.Matches(ClientData.CREATE_TYPE, "abc", _relyingParty));
        Assert.False(clientData.Matches(ClientData.GET_TYPE, "other", _relyingParty));
        Assert.False(
            clientData.Matches(
                ClientData.GET_TYPE,
                "abc",
                new PasskeyRelyingParty("other.com", "O")
            )
        );
        Assert.False(
            ClientData
                .Parse(
                    FakeAuthenticator.ClientDataJson(
                        "webauthn.get",
                        "abc",
                        "https://example.com",
                        true
                    )
                )!
                .Matches(ClientData.GET_TYPE, "abc", _relyingParty)
        );
    }
}
