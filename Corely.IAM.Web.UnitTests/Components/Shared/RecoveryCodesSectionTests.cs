using Corely.IAM.Models;
using Corely.IAM.RecoveryCodes.Models;
using Corely.IAM.Services;
using Corely.IAM.Web.Components.Shared;
using Corely.IAM.Web.Services;
using Corely.IAM.Web.UnitTests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using TestContext = Bunit.TestContext;

namespace Corely.IAM.Web.UnitTests.Components.Shared;

public class RecoveryCodesSectionTests : TestContext
{
    private readonly Mock<IMfaService> _mfaService = new();

    public RecoveryCodesSectionTests()
    {
        Services.AddSingleton<IOperationScopes>(new InlineOperationScopes(Services));
        Services.AddSingleton(_mfaService.Object);
        Services.AddSingleton(new Mock<IBlazorUserContextAccessor>().Object);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private void Arrange(bool totp, int passkeys, int remaining) =>
        _mfaService
            .Setup(x => x.GetSecondFactorStatusAsync())
            .ReturnsAsync(
                new SecondFactorStatusResult(
                    SecondFactorStatusResultCode.Success,
                    string.Empty,
                    totp,
                    passkeys,
                    null,
                    remaining,
                    true
                )
            );

    [Fact]
    public void Section_IsHidden_WithNoSecondFactor()
    {
        Arrange(totp: false, passkeys: 0, remaining: 0);

        var cut = Render<RecoveryCodesSection>();

        Assert.DoesNotContain("Recovery Codes", cut.Markup);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void Section_IsShown_WithEitherFactor(bool totp, int passkeys)
    {
        Arrange(totp, passkeys, remaining: 10);

        var cut = Render<RecoveryCodesSection>();

        Assert.Contains("10 recovery codes left.", cut.Markup);
    }

    [Theory]
    [InlineData(1, "1 recovery code left.", false)]
    [InlineData(0, "0 recovery codes left.", true)]
    public void Count_IsWorded_AndWarnsWhenNoneAreLeft(int remaining, string text, bool warns)
    {
        Arrange(totp: true, passkeys: 0, remaining);

        var cut = Render<RecoveryCodesSection>();

        var count = cut.Find("p.mb-2");
        Assert.Contains(text, count.TextContent);
        Assert.Equal(warns, count.ClassList.Contains("text-warning"));
    }

    [Fact]
    public void Regenerate_ShowsTheNewCodes()
    {
        Arrange(totp: true, passkeys: 0, remaining: 2);
        _mfaService
            .Setup(x => x.RegenerateRecoveryCodesAsync(It.IsAny<RegenerateRecoveryCodesRequest>()))
            .ReturnsAsync(
                new RegenerateRecoveryCodesResult(
                    RegenerateRecoveryCodesResultCode.Success,
                    string.Empty,
                    ["AAAA-BBBB", "CCCC-DDDD"]
                )
            );
        var cut = Render<RecoveryCodesSection>();

        Regenerate(cut, "123456");

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("AAAA-BBBB", cut.Markup);
            Assert.Contains("Your old ones no longer work.", cut.Markup);
        });
    }

    [Fact]
    public void Regenerate_ShowsWhyItFailed()
    {
        Arrange(totp: true, passkeys: 0, remaining: 2);
        _mfaService
            .Setup(x => x.RegenerateRecoveryCodesAsync(It.IsAny<RegenerateRecoveryCodesRequest>()))
            .ReturnsAsync(
                new RegenerateRecoveryCodesResult(
                    RegenerateRecoveryCodesResultCode.NoSecondFactorError,
                    "No second factor",
                    null
                )
            );
        var cut = Render<RecoveryCodesSection>();

        Regenerate(cut, "123456");

        cut.WaitForAssertion(() => Assert.Contains("No second factor", cut.Markup));
    }

    [Fact]
    public void Regenerate_SendsTheTrimmedProof_AndAsksForNothingUntilConfirmed()
    {
        Arrange(totp: true, passkeys: 0, remaining: 2);
        _mfaService
            .Setup(x => x.RegenerateRecoveryCodesAsync(It.IsAny<RegenerateRecoveryCodesRequest>()))
            .ReturnsAsync(
                new RegenerateRecoveryCodesResult(
                    RegenerateRecoveryCodesResultCode.Success,
                    string.Empty,
                    ["AAAA-BBBB"]
                )
            );
        var cut = Render<RecoveryCodesSection>();

        Click(cut, "Regenerate Recovery Codes");
        Assert.Single(cut.FindAll(".modal"));
        _mfaService.Verify(
            x => x.RegenerateRecoveryCodesAsync(It.IsAny<RegenerateRecoveryCodesRequest>()),
            Times.Never
        );

        cut.Find(".modal input[autocomplete=one-time-code]").Change(" 123456 ");
        Click(cut, "Regenerate");

        _mfaService.Verify(x =>
            x.RegenerateRecoveryCodesAsync(new RegenerateRecoveryCodesRequest("123456", null))
        );
    }

    [Fact]
    public void Regenerate_CanBeCancelled()
    {
        Arrange(totp: true, passkeys: 0, remaining: 2);
        var cut = Render<RecoveryCodesSection>();

        Click(cut, "Regenerate Recovery Codes");
        Click(cut, "Cancel");

        Assert.Empty(cut.FindAll(".modal"));
        _mfaService.Verify(
            x => x.RegenerateRecoveryCodesAsync(It.IsAny<RegenerateRecoveryCodesRequest>()),
            Times.Never
        );
    }

    private static void Click(IRenderedComponent<RecoveryCodesSection> cut, string text) =>
        cut.FindAll("button").Single(b => b.TextContent.Trim() == text).Click();

    private static void Regenerate(IRenderedComponent<RecoveryCodesSection> cut, string code)
    {
        Click(cut, "Regenerate Recovery Codes");
        cut.Find(".modal input[autocomplete=one-time-code]").Change(code);
        Click(cut, "Regenerate");
    }

    [Fact]
    public void IssuedCodes_AreShownOnce_AndKeptAcrossARevision()
    {
        Arrange(totp: true, passkeys: 0, remaining: 10);
        string[] issued = ["AAAA-BBBB", "CCCC-DDDD"];

        var cut = Render<RecoveryCodesSection>(p => p.Add(x => x.IssuedCodes, issued));
        Assert.Contains("AAAA-BBBB", cut.Markup);

        cut.Render(p => p.Add(x => x.Revision, 1).Add(x => x.IssuedCodes, issued));
        Assert.Contains("AAAA-BBBB", cut.Markup);
    }

    [Fact]
    public void IssuedCodes_AreDropped_OnceNoSecondFactorRemains()
    {
        Arrange(totp: true, passkeys: 0, remaining: 10);
        string[] issued = ["AAAA-BBBB"];
        var cut = Render<RecoveryCodesSection>(p => p.Add(x => x.IssuedCodes, issued));

        Arrange(totp: false, passkeys: 0, remaining: 0);
        cut.Render(p => p.Add(x => x.Revision, 1).Add(x => x.IssuedCodes, issued));

        Assert.DoesNotContain("AAAA-BBBB", cut.Markup);
    }

    [Fact]
    public void IssuedCodes_OpenInAModal_ThatHidesThemOnceSaved()
    {
        Arrange(totp: true, passkeys: 0, remaining: 10);
        string[] issued = ["AAAA-BBBB", "CCCC-DDDD"];

        var cut = Render<RecoveryCodesSection>(p => p.Add(x => x.IssuedCodes, issued));

        var modal = cut.Find(".modal");
        Assert.Contains("Save your recovery codes", modal.TextContent);
        Assert.Contains("AAAA-BBBB", modal.TextContent);
        Assert.Contains("Copy all", modal.TextContent);

        cut.FindAll(".modal button")
            .Single(b => b.TextContent.Trim() == "I've saved my recovery codes")
            .Click();

        Assert.Empty(cut.FindAll(".modal"));
        Assert.DoesNotContain("AAAA-BBBB", cut.Markup);

        cut.Render(p => p.Add(x => x.Revision, 1).Add(x => x.IssuedCodes, issued));
        Assert.DoesNotContain("AAAA-BBBB", cut.Markup);
    }
}
