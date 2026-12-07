using Corely.IAM.Invitations.Models;
using Corely.IAM.Services;
using Corely.IAM.Web.Components.Invitations;
using Corely.IAM.Web.Services;
using Corely.IAM.Web.UnitTests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using TestContext = Bunit.TestContext;

namespace Corely.IAM.Web.UnitTests.Components.Invitations;

public class AcceptInvitationTests : TestContext
{
    private static readonly Guid AccountId = Guid.CreateVersion7();
    private readonly Mock<IInvitationService> _invitations = new();

    public AcceptInvitationTests()
    {
        Services.AddSingleton<IOperationScopes>(new InlineOperationScopes(Services));
        Services.AddSingleton<IIamWebLinks>(new FakeIamWebLinks());
        var userContext = new Mock<IBlazorUserContextAccessor>();
        userContext
            .Setup(x => x.GetUserContextAsync())
            .ReturnsAsync(PageTestHelpers.CreateUserContext());
        Services.AddSingleton(userContext.Object);
        Services.AddSingleton(_invitations.Object);
        _invitations
            .Setup(x => x.AcceptInvitationAsync(It.IsAny<AcceptInvitationRequest>()))
            .ReturnsAsync(
                new AcceptInvitationResult(AcceptInvitationResultCode.Success, "", AccountId)
            );
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private string AcceptFrom(string page)
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(page);
        var cut = Render<AcceptInvitation>();
        cut.WaitForAssertion(() => cut.Find("button"));

        cut.Find("button").Click();

        return Uri.UnescapeDataString(navigation.Uri);
    }

    [Fact]
    public void Accepting_ReturnsToTheReturnUrl_ThroughTheAccountSwitch()
    {
        var uri = AcceptFrom("/accept-invitation?token=abc&returnUrl=%2Foauth%2Fauthorize");

        Assert.EndsWith($"?accountId={AccountId}&returnUrl=/oauth/authorize", uri);
    }

    [Theory]
    [InlineData("/accept-invitation?token=abc")]
    [InlineData("/accept-invitation?token=abc&returnUrl=https%3A%2F%2Fevil.example")]
    public void Accepting_GoesToTheDashboard_WithoutALocalReturnUrl(string page)
    {
        var uri = AcceptFrom(page);

        Assert.EndsWith($"returnUrl={FakeIamWebLinks.PREFIX}/dashboard", uri);
    }
}
