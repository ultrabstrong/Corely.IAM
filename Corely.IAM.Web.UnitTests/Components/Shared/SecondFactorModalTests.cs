using Corely.IAM.Models;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Services;
using Corely.IAM.Web.Components.Shared;
using Corely.IAM.Web.Services;
using Corely.IAM.Web.UnitTests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using TestContext = Bunit.TestContext;

namespace Corely.IAM.Web.UnitTests.Components.Shared;

public class SecondFactorModalTests : TestContext
{
    private readonly Mock<IMfaService> _mfaService = new();
    private readonly List<(string? Code, PasskeyAssertion? Assertion)> _proofs = [];

    public SecondFactorModalTests()
    {
        Services.AddSingleton<IOperationScopes>(new InlineOperationScopes(Services));
        Services.AddSingleton(_mfaService.Object);
        Services.AddSingleton(new Mock<IBlazorUserContextAccessor>().Object);
        JSInterop.Mode = JSRuntimeMode.Loose;
        _mfaService
            .Setup(x => x.GetSecondFactorStatusAsync())
            .ReturnsAsync(
                new SecondFactorStatusResult(
                    SecondFactorStatusResultCode.Success,
                    string.Empty,
                    true,
                    1,
                    null,
                    10,
                    true
                )
            );
    }

    private IRenderedComponent<SecondFactorModal> Open(string? error = null)
    {
        var cut = Render<SecondFactorModal>();
        cut.InvokeAsync(() =>
            cut.Instance.Show(
                "Add a passkey",
                null,
                "Continue",
                (code, assertion) =>
                {
                    _proofs.Add((code, assertion));
                    return Task.FromResult(error);
                }
            )
        );
        return cut;
    }

    private static void Click(IRenderedComponent<SecondFactorModal> cut, string text) =>
        cut.FindAll("button").Single(b => b.TextContent.Trim() == text).Click();

    [Fact]
    public void Modal_IsHidden_UntilShown() =>
        Assert.Empty(Render<SecondFactorModal>().FindAll(".modal"));

    [Fact]
    public void Continue_WithNothingEntered_AsksForTheCode_AndDoesNotGoOn()
    {
        var cut = Open();

        Click(cut, "Continue");

        Assert.Contains("Enter the code first.", cut.Markup);
        Assert.Empty(_proofs);
    }

    [Fact]
    public void Continue_GoesOnWithTheTrimmedCode_AndCloses()
    {
        var cut = Open();

        cut.Find("input[autocomplete=one-time-code]").Change(" 123456 ");
        Click(cut, "Continue");

        Assert.Equal([("123456", (PasskeyAssertion?)null)], _proofs);
        Assert.Empty(cut.FindAll(".modal"));
    }

    [Fact]
    public void UsePasskey_GoesOnWithTheAssertion()
    {
        var assertion = new PasskeyAssertion("cred", "data", "client", "sig", null);
        _mfaService
            .Setup(x => x.StartPasskeyReauthenticationAsync())
            .ReturnsAsync(
                new StartPasskeyVerificationResult(
                    StartPasskeyVerificationResultCode.Success,
                    string.Empty,
                    "{}"
                )
            );
        JSInterop
            .SetupModule(SecondFactorInput.PASSKEY_SCRIPT)
            .Setup<PasskeyAssertion>("get", _ => true)
            .SetResult(assertion);
        var cut = Open();

        Click(cut, "Use a passkey");

        cut.WaitForAssertion(() => Assert.Equal([((string?)null, assertion)], _proofs));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".modal")));
    }

    [Fact]
    public void AnError_KeepsTheModalOpen_WithTheReason_AndClearsTheCode()
    {
        var cut = Open("Invalid second factor");

        cut.Find("input[autocomplete=one-time-code]").Change("000000");
        Click(cut, "Continue");

        Assert.Contains("Invalid second factor", cut.Find(".modal").TextContent);
        Assert.Equal(
            string.Empty,
            cut.Find("input[autocomplete=one-time-code]").GetAttribute("value") ?? string.Empty
        );
    }

    [Fact]
    public void Cancel_Closes_WithoutGoingOn()
    {
        var cut = Open();

        Click(cut, "Cancel");

        Assert.Empty(cut.FindAll(".modal"));
        Assert.Empty(_proofs);
    }

    [Fact]
    public void PasskeyOnly_OffersThePasskey_WithNoContinue_UntilARecoveryCodeIsChosen()
    {
        _mfaService
            .Setup(x => x.GetSecondFactorStatusAsync())
            .ReturnsAsync(
                new SecondFactorStatusResult(
                    SecondFactorStatusResultCode.Success,
                    string.Empty,
                    false,
                    1,
                    null,
                    10,
                    true
                )
            );
        var cut = Open();

        Assert.Contains("Use a passkey", cut.Markup);
        Assert.Empty(cut.FindAll("input"));
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Trim() == "Continue");

        Click(cut, "Use a recovery code instead");

        Assert.Equal("Recovery code", cut.Find("input").GetAttribute("placeholder"));
        Assert.Contains(cut.FindAll("button"), b => b.TextContent.Trim() == "Continue");
    }
}
