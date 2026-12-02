using Corely.IAM.Web.Security;
using Microsoft.AspNetCore.WebUtilities;

namespace Corely.IAM.Web.UnitTests.Security;

public class OAuthAuthorizeStateTests
{
    private static readonly DateTime _sealed = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static OAuthAuthorizeState State(string? state = "st") =>
        new(
            "app",
            "com.example.app:/callback",
            state,
            "challenge",
            ["openid"],
            null,
            false,
            _sealed
        );

    [Fact]
    public void IsFreshSignIn_IsTrue_ForASessionStartedAfterTheRequest() =>
        Assert.True(State().IsFreshSignIn(_sealed.AddSeconds(5)));

    [Fact]
    public void IsFreshSignIn_IsTrue_ForASessionStartedAtTheSameMoment() =>
        Assert.True(State().IsFreshSignIn(_sealed));

    [Fact]
    public void IsFreshSignIn_IsFalse_ForAnOlderSession() =>
        Assert.False(State().IsFreshSignIn(_sealed.AddSeconds(-1)));

    [Fact]
    public void IsFreshSignIn_IsFalse_WithNoSession() => Assert.False(State().IsFreshSignIn(null));

    [Fact]
    public void CodeRedirect_CarriesTheCodeStateAndIssuer()
    {
        var uri = State().CodeRedirect("the-code", "https://auth.example.com");

        var query = QueryHelpers.ParseQuery(uri[uri.IndexOf('?')..]);
        Assert.StartsWith("com.example.app:/callback?", uri);
        Assert.Equal("the-code", query["code"]);
        Assert.Equal("st", query["state"]);
        Assert.Equal("https://auth.example.com", query["iss"]);
    }

    [Fact]
    public void CodeRedirect_LeavesOutAStateThatWasNotSent()
    {
        var uri = State(state: null).CodeRedirect("c", "https://auth.example.com");

        Assert.DoesNotContain("state=", uri);
    }
}
