using Corely.IAM.Web.Configuration;

namespace Corely.IAM.Web.UnitTests.Configuration;

public class OAuthNativeClientTests
{
    private static OAuthNativeClient Client(params string[] redirectUris) =>
        new("app", "Acme", redirectUris);

    [Theory]
    [InlineData("https://app.example.com/oauth/callback")]
    [InlineData("com.example.app:/oauth/callback")]
    public void Accepts_AnExactMatch(string redirectUri) =>
        Assert.True(Client(redirectUri).Accepts(redirectUri));

    [Theory]
    [InlineData("https://app.example.com/oauth/callbacks")]
    [InlineData("https://app.example.com/oauth/callback?x=1")]
    [InlineData("https://app.example.com/OAuth/callback")]
    [InlineData("com.example.app:/oauth/callbackx")]
    [InlineData("")]
    [InlineData(null)]
    public void Refuses_AnythingButAnExactMatch(string? redirectUri) =>
        Assert.False(
            Client("https://app.example.com/oauth/callback", "com.example.app:/oauth/callback")
                .Accepts(redirectUri)
        );

    [Theory]
    [InlineData("http://127.0.0.1/callback", "http://127.0.0.1:51234/callback")]
    [InlineData("http://127.0.0.1:8080/callback", "http://127.0.0.1:9000/callback")]
    [InlineData("http://[::1]/callback", "http://[::1]:51234/callback")]
    public void Accepts_AnyPort_OnALoopbackAddress(string registered, string requested) =>
        Assert.True(Client(registered).Accepts(requested));

    [Theory]
    [InlineData("http://127.0.0.1:51234/other")]
    [InlineData("http://[::1]:51234/callback")]
    [InlineData("http://localhost:51234/callback")]
    [InlineData("https://127.0.0.1:51234/callback")]
    public void Refuses_ALoopbackRequestThatDiffersInMoreThanThePort(string requested) =>
        Assert.False(Client("http://127.0.0.1/callback").Accepts(requested));

    [Fact]
    public void Problems_IsEmpty_ForEachKindOfRedirect() =>
        Assert.Empty(
            Client(
                    "https://app.example.com/cb",
                    "com.example.app:/cb",
                    "http://127.0.0.1/cb",
                    "http://[::1]/cb"
                )
                .Problems()
        );

    [Theory]
    [InlineData("http://localhost/cb")]
    [InlineData("http://app.example.com/cb")]
    [InlineData("myapp:/cb")]
    [InlineData("https://app.example.com/cb#fragment")]
    [InlineData("/relative")]
    public void Problems_NamesARedirectThatCannotBeRegistered(string redirectUri) =>
        Assert.Single(Client(redirectUri).Problems());

    [Fact]
    public void Problems_NamesAMissingIdNameAndRedirect() =>
        Assert.Equal(3, new OAuthNativeClient("", "", []).Problems().Count);
}
