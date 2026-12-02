using Corely.IAM.Accounts.Models;
using Corely.IAM.Models;
using Corely.IAM.Platform.Models;
using Corely.IAM.Platform.Providers;
using Corely.IAM.Security.Models;
using Corely.IAM.Services;
using Corely.IAM.Users.Models;
using Corely.IAM.Web.Components.Shared;
using Corely.IAM.Web.Configuration;
using Corely.IAM.Web.Security;
using Corely.IAM.Web.Services;
using Corely.IAM.Web.UnitTests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TestContext = Bunit.TestContext;

namespace Corely.IAM.Web.UnitTests.Components.Shared;

public class SessionsSectionTests : TestContext
{
    private readonly Mock<IAuthenticationService> _authenticationService = new();
    private readonly Mock<ISecurityPolicyProvider> _policyProvider = new();
    private readonly Account _account = new() { Id = Guid.CreateVersion7(), AccountName = "Acme" };
    private readonly DateTime _now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    public SessionsSectionTests()
    {
        var options = new IAMWebOptions();
        options.OAuthNativeClients.Add(
            new OAuthNativeClient("app", "Acme for iOS", ["com.acme.app:/cb"])
        );
        Services.AddSingleton<IOperationScopes>(new InlineOperationScopes(Services));
        Services.AddSingleton(_authenticationService.Object);
        Services.AddSingleton(_policyProvider.Object);
        Services.AddSingleton(new Mock<IBlazorUserContextAccessor>().Object);
        Services.AddSingleton<IOAuthClientProvider>(
            new OAuthClientProvider(Options.Create(options))
        );
        JSInterop.Mode = JSRuntimeMode.Loose;
        RecordIpAddresses(true);
    }

    private void RecordIpAddresses(bool record) =>
        _policyProvider
            .Setup(p => p.GetPolicyAsync())
            .ReturnsAsync(SecurityPolicy.Default with { RecordSessionIpAddress = record });

    private UserSession Session(
        bool current = false,
        string? clientId = null,
        SessionDevice? device = null,
        string? ip = "203.0.113.7"
    ) =>
        new(Guid.CreateVersion7(), "d", _account.Id, _now, _now.AddDays(1), current)
        {
            OAuthClientId = clientId,
            StartedUtc = _now.AddHours(-1),
            Device = device,
            IpAddress = ip,
        };

    private void Arrange(params UserSession[] sessions) =>
        _authenticationService
            .Setup(s => s.ListSessionsAsync())
            .ReturnsAsync(
                new RetrieveListResult<UserSession>(
                    RetrieveResultCode.Success,
                    "",
                    new PagedResult<UserSession>([.. sessions], sessions.Length, 1, false)
                )
            );

    private IRenderedComponent<SessionsSection> Render() =>
        Render<SessionsSection>(p => p.Add(c => c.Accounts, (IReadOnlyList<Account>)[_account]));

    [Fact]
    public void Lists_ABrowserSession_WithItsDeviceAddressAndAccount()
    {
        Arrange(
            Session(
                current: true,
                device: new SessionDevice { Browser = "Chrome", OperatingSystem = "Windows" }
            )
        );

        var cut = Render();

        Assert.Contains("Chrome on Windows", cut.Markup);
        Assert.Contains("203.0.113.7", cut.Markup);
        Assert.Contains("Acme", cut.Markup);
        Assert.Contains("This device", cut.Markup);
    }

    [Fact]
    public void Lists_AnAppSession_WithTheAppsNameAboveTheDevice()
    {
        Arrange(
            Session(
                clientId: "app",
                device: new SessionDevice { Browser = "Safari", OperatingSystem = "iOS" }
            )
        );

        var cut = Render();

        Assert.Contains("Acme for iOS", cut.Markup);
        Assert.Contains("Safari on iOS", cut.Markup);
        Assert.DoesNotContain("This device", cut.Markup);
    }

    [Fact]
    public void Lists_AnUnregisteredApp_ByItsClientId()
    {
        Arrange(Session(clientId: "retired-app"));

        Assert.Contains("retired-app", Render().Markup);
    }

    [Fact]
    public void HidesTheAddressColumn_WhenAddressesAreNotRecorded()
    {
        RecordIpAddresses(false);
        Arrange(Session(current: true));

        var cut = Render();

        Assert.DoesNotContain("IP address", cut.Markup);
        Assert.DoesNotContain("203.0.113.7", cut.Markup);
    }

    [Fact]
    public void OffersSignOutEverywhereElse_OnlyWithAnotherSession()
    {
        Arrange(Session(current: true));
        Assert.DoesNotContain("Sign out everywhere else", Render().Markup);

        Arrange(Session(current: true), Session());
        Assert.Contains("Sign out everywhere else", Render().Markup);
    }

    [Fact]
    public void RevokingAnotherSession_ConfirmsThenReloads()
    {
        var other = Session(clientId: "app");
        Arrange(Session(current: true), other);
        _authenticationService
            .Setup(s => s.RevokeSessionAsync(It.IsAny<RevokeSessionRequest>()))
            .ReturnsAsync(new ModifyResult(ModifyResultCode.Success, ""));
        var cut = Render();

        cut.FindAll("button[title='Sign out']")[1].Click();
        Assert.Contains("Sign out of Acme for iOS?", cut.Markup);
        cut.FindAll(".modal-footer button").Last().Click();

        _authenticationService.Verify(
            s => s.RevokeSessionAsync(new RevokeSessionRequest(other.SessionId)),
            Times.Once
        );
        Assert.Contains("Signed out.", cut.Markup);
    }

    [Fact]
    public void RevokingThisSession_SignsThisBrowserOut()
    {
        var current = Session(current: true);
        Arrange(current);
        _authenticationService
            .Setup(s => s.RevokeSessionAsync(It.IsAny<RevokeSessionRequest>()))
            .ReturnsAsync(new ModifyResult(ModifyResultCode.Success, ""));
        var navigation = Services.GetRequiredService<NavigationManager>();
        var cut = Render();

        cut.Find("button[title='Sign out']").Click();
        cut.FindAll(".modal-footer button").Last().Click();

        Assert.EndsWith(AppRoutes.SignOut, navigation.Uri);
    }

    [Fact]
    public void SignOutEverywhereElse_ConfirmsThenRevokesTheOthers()
    {
        Arrange(Session(current: true), Session());
        _authenticationService
            .Setup(s => s.RevokeOtherSessionsAsync())
            .ReturnsAsync(new ModifyResult(ModifyResultCode.Success, ""));
        var cut = Render();

        cut.FindAll("button")
            .First(b => b.TextContent.Contains("Sign out everywhere else"))
            .Click();
        cut.FindAll(".modal-footer button").Last().Click();

        _authenticationService.Verify(s => s.RevokeOtherSessionsAsync(), Times.Once);
    }
}
