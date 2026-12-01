using Corely.IAM.Models;
using Corely.IAM.Services;
using Corely.IAM.Users.Enums;
using Corely.IAM.Users.Models;
using Corely.IAM.Web.Components.Shared;
using Corely.IAM.Web.Services;
using Corely.IAM.Web.UnitTests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using TestContext = Bunit.TestContext;

namespace Corely.IAM.Web.UnitTests.Components.Shared;

public class DefaultSecondFactorTests : TestContext
{
    private const string SET_AS_DEFAULT = "Set as default 2FA";

    private readonly Mock<IMfaService> _mfaService = new();

    public DefaultSecondFactorTests()
    {
        Services.AddSingleton<IOperationScopes>(new InlineOperationScopes(Services));
        Services.AddSingleton(_mfaService.Object);
        Services.AddSingleton(new Mock<IBlazorUserContextAccessor>().Object);
    }

    private static SecondFactorStatusResult Status(
        bool totp,
        int passkeys,
        SecondFactor? preferred
    ) =>
        new(
            SecondFactorStatusResultCode.Success,
            string.Empty,
            totp,
            passkeys,
            preferred,
            10,
            true
        );

    private IRenderedComponent<DefaultSecondFactor> RenderFor(
        SecondFactor factor,
        SecondFactorStatusResult status,
        Action? onChanged = null,
        Action<string>? onError = null
    ) =>
        Render<DefaultSecondFactor>(p =>
            p.Add(x => x.Factor, factor)
                .Add(x => x.Status, status)
                .Add(x => x.OnChanged, () => onChanged?.Invoke())
                .Add(x => x.OnError, (string e) => onError?.Invoke(e))
        );

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void ShowsNothing_WithOnlyOneFactor(bool totp, int passkeys)
    {
        var cut = RenderFor(SecondFactor.Totp, Status(totp, passkeys, null));

        Assert.Equal(string.Empty, cut.Markup.Trim());
    }

    [Theory]
    [InlineData(SecondFactor.Passkey, null, true)]
    [InlineData(SecondFactor.Totp, null, false)]
    [InlineData(SecondFactor.Totp, SecondFactor.Totp, true)]
    [InlineData(SecondFactor.Passkey, SecondFactor.Totp, false)]
    public void TheDefaultShowsABadge_AndTheOtherABadgeButton(
        SecondFactor factor,
        SecondFactor? preferred,
        bool isDefault
    )
    {
        var cut = RenderFor(factor, Status(true, 1, preferred));

        Assert.Equal(isDefault, cut.Markup.Contains("Default 2FA"));
        Assert.Equal(
            !isDefault,
            cut.FindAll("button").Any(b => b.TextContent.Trim() == SET_AS_DEFAULT)
        );
    }

    [Fact]
    public void SetAsDefault_SavesTheFactor_AndReportsTheChange()
    {
        _mfaService
            .Setup(x =>
                x.ModifyPreferredSecondFactorAsync(It.IsAny<UpdatePreferredSecondFactorRequest>())
            )
            .ReturnsAsync(new ModifyResult(ModifyResultCode.Success, string.Empty));
        var changed = false;
        var cut = RenderFor(
            SecondFactor.Totp,
            Status(true, 1, null),
            onChanged: () => changed = true
        );

        cut.Find("button").Click();

        _mfaService.Verify(x =>
            x.ModifyPreferredSecondFactorAsync(
                new UpdatePreferredSecondFactorRequest(SecondFactor.Totp)
            )
        );
        Assert.True(changed);
    }

    [Fact]
    public void SetAsDefault_ReportsWhyItFailed()
    {
        _mfaService
            .Setup(x =>
                x.ModifyPreferredSecondFactorAsync(It.IsAny<UpdatePreferredSecondFactorRequest>())
            )
            .ReturnsAsync(new ModifyResult(ModifyResultCode.ValidationError, "Needs both"));
        string? error = null;
        var cut = RenderFor(SecondFactor.Totp, Status(true, 1, null), onError: e => error = e);

        cut.Find("button").Click();

        Assert.Equal("Needs both", error);
    }
}
