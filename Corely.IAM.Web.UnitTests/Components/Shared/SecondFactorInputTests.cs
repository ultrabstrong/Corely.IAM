using Corely.IAM.Models;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Services;
using Corely.IAM.Web.Components.Shared;
using Corely.IAM.Web.Services;
using Corely.IAM.Web.UnitTests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using TestContext = Bunit.TestContext;

namespace Corely.IAM.Web.UnitTests.Components.Shared;

public class SecondFactorInputTests : TestContext
{
    private const string USE_PASSKEY = "Use a passkey";

    private readonly Mock<IMfaService> _mfaService = new();

    public SecondFactorInputTests()
    {
        Services.AddSingleton<IOperationScopes>(new InlineOperationScopes(Services));
        Services.AddSingleton(_mfaService.Object);
        Services.AddSingleton(new Mock<IBlazorUserContextAccessor>().Object);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private void Arrange(bool totp, int passkeys) =>
        _mfaService
            .Setup(x => x.GetSecondFactorStatusAsync())
            .ReturnsAsync(
                new SecondFactorStatusResult(
                    SecondFactorStatusResultCode.Success,
                    string.Empty,
                    totp,
                    passkeys,
                    null,
                    10,
                    true
                )
            );

    private void ArrangeStart(StartPasskeyVerificationResultCode resultCode, string message = "") =>
        _mfaService
            .Setup(x => x.StartPasskeyReauthenticationAsync())
            .ReturnsAsync(new StartPasskeyVerificationResult(resultCode, message, "{}"));

    [Fact]
    public void Input_IsHidden_WithNoSecondFactor()
    {
        Arrange(totp: false, passkeys: 0);

        var cut = Render<SecondFactorInput>();

        Assert.Empty(cut.FindAll("input"));
    }

    [Fact]
    public void Input_AsksForAnAuthenticatorCode_AndOffersNoPasskey_WithTotpOnly()
    {
        Arrange(totp: true, passkeys: 0);

        var cut = Render<SecondFactorInput>();

        Assert.Equal("Authenticator code", cut.Find("input").GetAttribute("placeholder"));
        Assert.DoesNotContain(USE_PASSKEY, cut.Markup);
    }

    [Fact]
    public void Input_OffersOnlyThePasskey_WithPasskeysOnly_AndNoRecoveryCodeBox()
    {
        Arrange(totp: false, passkeys: 1);

        var cut = Render<SecondFactorInput>();

        Assert.Empty(cut.FindAll("input"));
        Assert.Contains(USE_PASSKEY, cut.Markup);
    }

    [Fact]
    public void Code_IsBoundBackToTheParent()
    {
        Arrange(totp: true, passkeys: 0);
        string? code = null;

        var cut = Render<SecondFactorInput>(p =>
            p.Add(x => x.CodeChanged, (string? value) => code = value)
        );
        cut.Find("input").Change("123456");

        Assert.Equal("123456", code);
    }

    [Fact]
    public void UsePasskey_HandsTheBrowsersAssertionToTheParent()
    {
        Arrange(totp: false, passkeys: 1);
        ArrangeStart(StartPasskeyVerificationResultCode.Success);
        var assertion = new PasskeyAssertion("cred", "data", "client", "sig", null);
        JSInterop
            .SetupModule(SecondFactorInput.PASSKEY_SCRIPT)
            .Setup<PasskeyAssertion>("get", _ => true)
            .SetResult(assertion);
        PasskeyAssertion? received = null;

        var cut = Render<SecondFactorInput>(p =>
            p.Add(x => x.OnPasskeyAssertion, (PasskeyAssertion a) => received = a)
        );
        cut.FindAll("button").Single(b => b.TextContent.Trim() == USE_PASSKEY).Click();

        cut.WaitForAssertion(() => Assert.Same(assertion, received));
    }

    [Fact]
    public void UsePasskey_ShowsWhyItCouldNotStart()
    {
        Arrange(totp: false, passkeys: 1);
        ArrangeStart(
            StartPasskeyVerificationResultCode.PasskeysNotConfiguredError,
            "Not on this site"
        );
        var called = false;

        var cut = Render<SecondFactorInput>(p =>
            p.Add(x => x.OnPasskeyAssertion, (PasskeyAssertion _) => called = true)
        );
        cut.FindAll("button").Single(b => b.TextContent.Trim() == USE_PASSKEY).Click();

        cut.WaitForAssertion(() => Assert.Contains("Not on this site", cut.Markup));
        Assert.False(called);
    }

    [Fact]
    public void UsePasskey_OffersACodeInstead_WhenTheBrowserGivesNothing()
    {
        Arrange(totp: true, passkeys: 1);
        ArrangeStart(StartPasskeyVerificationResultCode.Success);
        JSInterop
            .SetupModule(SecondFactorInput.PASSKEY_SCRIPT)
            .Setup<PasskeyAssertion>("get", _ => true)
            .SetException(new JSException("cancelled"));

        var cut = Render<SecondFactorInput>();
        cut.FindAll("button").Single(b => b.TextContent.Trim() == USE_PASSKEY).Click();

        cut.WaitForAssertion(() =>
            Assert.Contains("The passkey was not used. Try again.", cut.Markup)
        );
    }

    [Theory]
    [InlineData(true, "Use my authenticator app instead")]
    [InlineData(false, "Don't use a recovery code")]
    public void RecoveryCode_IsBehindALink_WarnsItIsUsedUp_AndCanBeTakenBack(bool totp, string back)
    {
        Arrange(totp, passkeys: 1);
        var shown = new List<bool>();
        var cut = Render<SecondFactorInput>(p =>
            p.Add(x => x.OnCodeShownChanged, (bool value) => shown.Add(value))
        );
        Assert.DoesNotContain("uses up one of your recovery codes", cut.Markup);

        cut.FindAll("button")
            .Single(b => b.TextContent.Trim() == "Use a recovery code instead")
            .Click();

        Assert.Equal("Recovery code", cut.Find("input").GetAttribute("placeholder"));
        Assert.Contains("This uses up one of your recovery codes.", cut.Markup);
        Assert.True(shown[^1]);

        cut.FindAll("button").Single(b => b.TextContent.Trim() == back).Click();

        Assert.DoesNotContain("uses up one of your recovery codes", cut.Markup);
        Assert.Equal(totp, shown[^1]);
    }
}
