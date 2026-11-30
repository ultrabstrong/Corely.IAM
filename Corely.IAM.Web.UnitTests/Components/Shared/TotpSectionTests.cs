using Corely.IAM.Models;
using Corely.IAM.Services;
using Corely.IAM.TotpAuths.Models;
using Corely.IAM.Web.Components.Shared;
using Corely.IAM.Web.Services;
using Corely.IAM.Web.UnitTests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using TestContext = Bunit.TestContext;

namespace Corely.IAM.Web.UnitTests.Components.Shared;

public class TotpSectionTests : TestContext
{
    private const string SET_UP = "Set Up Authenticator App";

    private readonly Mock<IMfaService> _mfaService = new();

    public TotpSectionTests()
    {
        Services.AddSingleton<IOperationScopes>(new InlineOperationScopes(Services));
        Services.AddSingleton(_mfaService.Object);
        Services.AddSingleton(new Mock<IBlazorUserContextAccessor>().Object);
        JSInterop.Mode = JSRuntimeMode.Loose;
        _mfaService
            .Setup(x => x.EnableTotpAsync(It.IsAny<EnableTotpRequest>()))
            .ReturnsAsync(
                new EnableTotpResult(
                    EnableTotpResultCode.Success,
                    string.Empty,
                    "SECRET",
                    "otpauth://totp/x",
                    null
                )
            );
    }

    private void Arrange(int passkeys) =>
        _mfaService
            .Setup(x => x.GetSecondFactorStatusAsync())
            .ReturnsAsync(
                new SecondFactorStatusResult(
                    SecondFactorStatusResultCode.Success,
                    string.Empty,
                    false,
                    passkeys,
                    null,
                    passkeys > 0 ? 10 : 0,
                    true
                )
            );

    private static void UseRecoveryCode(IRenderedComponent<TotpSection> cut) =>
        cut.FindAll(".modal button")
            .Single(b => b.TextContent.Trim() == "Use a recovery code instead")
            .Click();

    private static void Click(IRenderedComponent<TotpSection> cut, string text) =>
        cut.FindAll("button").Single(b => b.TextContent.Trim() == text).Click();

    [Fact]
    public void SetUp_AsksForNoProof_ForTheFirstSecondFactor()
    {
        Arrange(passkeys: 0);
        var cut = Render<TotpSection>();

        Assert.Empty(cut.FindAll("input[autocomplete=one-time-code]"));
        Click(cut, SET_UP);

        _mfaService.Verify(x => x.EnableTotpAsync(new EnableTotpRequest(null, null)));
        cut.WaitForAssertion(() => Assert.Contains("Enter code to confirm", cut.Markup));
    }

    [Fact]
    public void SetUp_AsksForThePasskeyFactorInAModal_ThenStarts()
    {
        Arrange(passkeys: 1);
        var cut = Render<TotpSection>();

        Assert.Empty(cut.FindAll("input[autocomplete=one-time-code]"));
        Click(cut, SET_UP);
        _mfaService.Verify(x => x.EnableTotpAsync(It.IsAny<EnableTotpRequest>()), Times.Never);

        UseRecoveryCode(cut);
        cut.Find(".modal input[autocomplete=one-time-code]").Change(" ABCD-EFGH ");
        cut.FindAll(".modal button").Single(b => b.TextContent.Trim() == "Continue").Click();

        _mfaService.Verify(x => x.EnableTotpAsync(new EnableTotpRequest("ABCD-EFGH", null)));
        cut.WaitForAssertion(() =>
        {
            Assert.Empty(cut.FindAll(".modal"));
            Assert.Contains("Enter code to confirm", cut.Markup);
        });
    }

    [Fact]
    public void SetUp_ShowsWhyItWasRefused()
    {
        Arrange(passkeys: 1);
        _mfaService
            .Setup(x => x.EnableTotpAsync(It.IsAny<EnableTotpRequest>()))
            .ReturnsAsync(
                new EnableTotpResult(
                    EnableTotpResultCode.SecondFactorRequiredError,
                    "A second factor is required",
                    null,
                    null,
                    null
                )
            );
        var cut = Render<TotpSection>();

        Click(cut, SET_UP);
        UseRecoveryCode(cut);
        cut.Find(".modal input[autocomplete=one-time-code]").Change("WRONG-CODE");
        cut.FindAll(".modal button").Single(b => b.TextContent.Trim() == "Continue").Click();

        cut.WaitForAssertion(() =>
            Assert.Contains("A second factor is required", cut.Find(".modal").TextContent)
        );
        Assert.DoesNotContain("Enter code to confirm", cut.Markup);
    }

    [Fact]
    public void Confirm_HandsOnTheFirstRecoveryCodes_OnlyOnceConfirmed()
    {
        Arrange(passkeys: 0);
        _mfaService
            .Setup(x => x.EnableTotpAsync(It.IsAny<EnableTotpRequest>()))
            .ReturnsAsync(
                new EnableTotpResult(
                    EnableTotpResultCode.Success,
                    string.Empty,
                    "SECRET",
                    "otpauth://totp/x",
                    ["AAAA-BBBB"]
                )
            );
        _mfaService
            .Setup(x => x.ConfirmTotpAsync(It.IsAny<ConfirmTotpRequest>()))
            .ReturnsAsync(new ConfirmTotpResult(ConfirmTotpResultCode.Success, string.Empty));
        string[]? issued = null;
        var cut = Render<TotpSection>(p =>
            p.Add(x => x.OnRecoveryCodesIssued, (string[] codes) => issued = codes)
        );

        Click(cut, SET_UP);
        Assert.Null(issued);
        Assert.DoesNotContain("AAAA-BBBB", cut.Markup);

        cut.Find("#totp-confirm-code").Change("123456");
        Click(cut, "Confirm");

        cut.WaitForAssertion(() => Assert.Equal(["AAAA-BBBB"], issued));
    }
}
