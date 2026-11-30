using Corely.IAM.Passkeys.Models;
using Corely.IAM.Web.Extensions;

namespace Corely.IAM.Web.UnitTests.Extensions;

public class StringExtensionsTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(" 123456 ", "123456")]
    [InlineData("ABCD-EFGH", "ABCD-EFGH")]
    public void TrimmedOrNull_TrimsText_AndIsNullForBlank(string? text, string? expected)
    {
        Assert.Equal(expected, text.TrimmedOrNull());
    }

    [Fact]
    public void ToPasskeyAssertion_ReadsTheBrowsersCamelCaseJson()
    {
        const string json =
            """{"credentialId":"cred","authenticatorData":"data","clientDataJson":"client","signature":"sig","userHandle":"handle"}""";

        Assert.Equal(
            new PasskeyAssertion("cred", "data", "client", "sig", "handle"),
            json.ToPasskeyAssertion()
        );
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{not json")]
    public void ToPasskeyAssertion_IsNull_ForBlankOrBrokenJson(string? json)
    {
        Assert.Null(json.ToPasskeyAssertion());
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/accounts/1/users")]
    [InlineData("/grants?status=open")]
    public void AsLocalUrl_KeepsTheUrl_ForAPathOnThisSite(string url)
    {
        Assert.Equal(url, url.AsLocalUrl());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("https://evil.example")]
    [InlineData("//evil.example")]
    [InlineData("/\\evil.example")]
    [InlineData("evil.example")]
    [InlineData("~/home")]
    [InlineData("/home\r\nLocation: https://evil.example")]
    public void AsLocalUrl_IsNull_ForAnythingThatCouldLeaveTheSite(string? url)
    {
        Assert.Null(url.AsLocalUrl());
    }

    [Fact]
    public void WithReturnUrl_EscapesTheReturnUrl_ForReturnUrlWithQuery()
    {
        Assert.Equal(
            "/register?returnUrl=%2Faccept-invitation%3Ftoken%3Da.b",
            "/register".WithReturnUrl("/accept-invitation?token=a.b")
        );
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void WithReturnUrl_KeepsThePath_ForNoReturnUrl(string? returnUrl)
    {
        Assert.Equal("/register", "/register".WithReturnUrl(returnUrl));
    }
}
