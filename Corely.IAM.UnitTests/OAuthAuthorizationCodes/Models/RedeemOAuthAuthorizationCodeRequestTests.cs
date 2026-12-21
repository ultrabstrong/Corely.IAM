using Corely.IAM.OAuthAuthorizationCodes.Models;

namespace Corely.IAM.UnitTests.OAuthAuthorizationCodes.Models;

public class RedeemOAuthAuthorizationCodeRequestTests
{
    private static RedeemOAuthAuthorizationCodeRequest Request(string clientId, string? deviceId) =>
        new("code", clientId, "com.example.app:/callback", "verifier", "https://i", deviceId);

    [Fact]
    public void SessionDeviceId_IsNull_WithoutADeviceId() =>
        Assert.Null(Request("app", null).SessionDeviceId());

    [Fact]
    public void SessionDeviceId_IsScopedToTheClient() =>
        Assert.Equal("oauth:app:phone-1", Request("app", "phone-1").SessionDeviceId());

    [Fact]
    public void SessionDeviceId_DiffersBetweenClients_ForTheSameDevice() =>
        Assert.NotEqual(
            Request("app", "phone-1").SessionDeviceId(),
            Request("other-app", "phone-1").SessionDeviceId()
        );
}
