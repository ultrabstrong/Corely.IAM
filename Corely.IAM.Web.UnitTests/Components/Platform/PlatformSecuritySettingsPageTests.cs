using Corely.IAM.Models;
using Corely.IAM.Permissions.Providers;
using Corely.IAM.Platform.Models;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Services;
using Corely.IAM.Web.Components;
using Corely.IAM.Web.Components.Platform;
using Corely.IAM.Web.Services;
using Corely.IAM.Web.UnitTests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TestContext = Bunit.TestContext;

namespace Corely.IAM.Web.UnitTests.Components.Platform;

public class PlatformSecuritySettingsTests : TestContext
{
    private readonly Mock<IPlatformService> _platformService = new();
    private readonly Mock<IAuthorizationProvider> _authorizationProvider = new();
    private readonly Mock<IOpenIdProviderService> _openIdProviderService = new();
    private readonly SecurityPolicy _settings = SecurityPolicy.Default with
    {
        MaxLoginAttempts = 7,
    };

    public PlatformSecuritySettingsTests()
    {
        Services.AddSingleton<IOperationScopes>(new InlineOperationScopes(Services));
        var userContextAccessor = new Mock<IBlazorUserContextAccessor>();
        userContextAccessor
            .Setup(x => x.GetUserContextAsync())
            .ReturnsAsync(PageTestHelpers.CreateUserContext());
        Services.AddSingleton<IIamWebLinks>(new FakeIamWebLinks());
        Services.AddSingleton(userContextAccessor.Object);
        Services.AddSingleton(_platformService.Object);
        Services.AddSingleton(_authorizationProvider.Object);
        var registry = new Mock<IResourceTypeRegistry>();
        registry.Setup(x => x.GetAll()).Returns([]);
        Services.AddSingleton(registry.Object);
        Services.AddSingleton<ILogger<EntityPageBase>>(NullLogger<EntityPageBase>.Instance);
        ComponentFactories.AddStub<IdentityProvidersSection>();
        Services.AddSingleton(_openIdProviderService.Object);
        _openIdProviderService
            .Setup(x => x.GetIssuerJsonWebKeySetAsync())
            .ReturnsAsync(
                new AccountJsonWebKeySet([
                    new AccountJsonWebKey
                    {
                        KeyType = "RSA",
                        Use = "sig",
                        KeyId = AccountJsonWebKey.IssuerKeyIdFor(2),
                        Algorithm = "RS256",
                    },
                    new AccountJsonWebKey
                    {
                        KeyType = "RSA",
                        Use = "sig",
                        KeyId = AccountJsonWebKey.IssuerKeyIdFor(1),
                        Algorithm = "RS256",
                    },
                ])
            );
        _platformService
            .Setup(x => x.GetSecuritySettingsAsync())
            .ReturnsAsync(new GetSecuritySettingsResult(RetrieveResultCode.Success, "", _settings));
        _authorizationProvider
            .Setup(x =>
                x.IsAuthorizedAsync(
                    It.IsAny<Corely.IAM.Security.Enums.AuthAction>(),
                    It.IsAny<string>(),
                    It.IsAny<Guid[]>()
                )
            )
            .ReturnsAsync(true);
    }

    [Fact]
    public void Page_ShowsTheSettingsInForce_AndTheRecommendedMinimum()
    {
        var cut = Render<PlatformSecuritySettings>();

        cut.WaitForAssertion(() => Assert.Contains("8 or more is recommended", cut.Markup));
        Assert.Contains(">7<", cut.Markup.Replace(" ", ""));
    }

    [Fact]
    public void Page_ListsThePublishedIssuerKeyVersions()
    {
        var cut = Render<PlatformSecuritySettings>();

        cut.WaitForAssertion(() => Assert.Contains("issuer-sig-2, issuer-sig-1", cut.Markup));
    }

    [Fact]
    public void RotatingTheIssuerKey_AsksFirst_ThenRotates()
    {
        _openIdProviderService
            .Setup(x => x.RotateIssuerKeyAsync())
            .ReturnsAsync(new ModifyResult(ModifyResultCode.Success, ""));
        var cut = Render<PlatformSecuritySettings>();
        cut.WaitForAssertion(() => cut.FindAll("button").First(b => b.TextContent == "Rotate"));

        cut.FindAll("button").First(b => b.TextContent == "Rotate").Click();
        _openIdProviderService.Verify(x => x.RotateIssuerKeyAsync(), Times.Never);
        cut.Find(".modal-footer .btn-primary").Click();

        _openIdProviderService.Verify(x => x.RotateIssuerKeyAsync(), Times.Once);
        cut.WaitForAssertion(() =>
            Assert.Contains("The ID token signing key was rotated.", cut.Markup)
        );
    }

    [Fact]
    public void TheRotateButton_IsHidden_WithoutUpdate()
    {
        _authorizationProvider
            .Setup(x =>
                x.IsAuthorizedAsync(
                    Corely.IAM.Security.Enums.AuthAction.Update,
                    It.IsAny<string>(),
                    It.IsAny<Guid[]>()
                )
            )
            .ReturnsAsync(false);

        var cut = Render<PlatformSecuritySettings>();

        cut.WaitForAssertion(() => Assert.Contains("issuer-sig-2", cut.Markup));
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent == "Rotate");
    }

    [Fact]
    public void Save_SendsTheEditedSettings()
    {
        _platformService
            .Setup(x => x.UpdateSecuritySettingsAsync(It.IsAny<SecurityPolicy>()))
            .ReturnsAsync(new ModifyResult(ModifyResultCode.Success, ""));
        var cut = Render<PlatformSecuritySettings>();
        cut.WaitForAssertion(() => cut.FindAll("button").First(b => b.TextContent == "Edit"));

        cut.FindAll("button").Where(b => b.TextContent == "Edit").ElementAt(1).Click();
        cut.FindAll("input[type=number]")[0].Change("4");
        cut.FindAll("button").First(b => b.TextContent == "Save").Click();
        cut.Find(".modal-footer .btn-primary").Click();

        var expected = _settings with { MaxLoginAttempts = 4 };
        _platformService.Verify(x => x.UpdateSecuritySettingsAsync(expected), Times.Once);
        cut.WaitForAssertion(() => Assert.Contains("Sign in settings saved.", cut.Markup));
    }

    [Fact]
    public void Save_ListsTheChangesAndSavesNothingUntilConfirmed()
    {
        var cut = Render<PlatformSecuritySettings>();
        cut.WaitForAssertion(() => cut.FindAll("button").First(b => b.TextContent == "Edit"));

        cut.FindAll("button").Where(b => b.TextContent == "Edit").ElementAt(1).Click();
        cut.FindAll("input[type=number]")[0].Change("10");
        cut.FindAll("button").First(b => b.TextContent == "Save").Click();

        Assert.Contains(
            "Users can fail to sign in 10 times before being locked out, up from 7.",
            cut.Find(".modal-body li").TextContent
        );
        Assert.Contains(
            "Some of these changes weaken security or auditing for every account.",
            cut.Find(".modal-body").TextContent
        );
        cut.Find(".modal-footer .btn-secondary").Click();
        _platformService.Verify(
            x => x.UpdateSecuritySettingsAsync(It.IsAny<SecurityPolicy>()),
            Times.Never
        );
        Assert.Equal("10", cut.FindAll("input[type=number]")[0].GetAttribute("value"));
    }

    [Fact]
    public void Edit_LeavesTheOtherSectionsEditable()
    {
        var cut = Render<PlatformSecuritySettings>();
        cut.WaitForAssertion(() =>
            Assert.Equal(6, cut.FindAll("button").Count(b => b.TextContent == "Edit"))
        );

        cut.FindAll("button").Where(b => b.TextContent == "Edit").ElementAt(2).Click();

        Assert.Equal(5, cut.FindAll("button").Count(b => b.TextContent == "Edit"));
        Assert.Equal(2, cut.FindAll("input[type=number]").Count);
        Assert.Empty(cut.FindAll("input[type=checkbox]"));
    }

    [Fact]
    public void Save_SendsOnlyItsOwnSection_WhileAnotherIsOpen()
    {
        _platformService
            .Setup(x => x.UpdateSecuritySettingsAsync(It.IsAny<SecurityPolicy>()))
            .ReturnsAsync(new ModifyResult(ModifyResultCode.Success, ""));
        var cut = Render<PlatformSecuritySettings>();
        cut.WaitForAssertion(() => cut.FindAll("button").First(b => b.TextContent == "Edit"));

        cut.FindAll("button").Where(b => b.TextContent == "Edit").ElementAt(1).Click();
        cut.FindAll("button").First(b => b.TextContent == "Edit").Click();
        cut.Find("input[aria-label='Minimum length']").Change("12");
        cut.Find("input[aria-label='Failed sign ins before lockout']").Change("4");
        cut.FindAll("button").Where(b => b.TextContent == "Save").ElementAt(1).Click();
        cut.Find(".modal-footer .btn-primary").Click();

        var expected = _settings with { MaxLoginAttempts = 4 };
        _platformService.Verify(x => x.UpdateSecuritySettingsAsync(expected), Times.Once);
        Assert.Equal("12", cut.Find("input[aria-label='Minimum length']").GetAttribute("value"));
    }

    [Fact]
    public void Page_ShowsRulesAsEnabledOrDisabled_AndRangesBesideValues()
    {
        var cut = Render<PlatformSecuritySettings>();

        cut.WaitForAssertion(() =>
            Assert.Equal(
                _settings.RequireUppercase ? "Enabled" : "Disabled",
                cut.Find("#requireUppercase .badge").TextContent
            )
        );
        Assert.Contains(
            $"Range {SecurityPolicy.MAX_LOGIN_ATTEMPTS_MIN} to {SecurityPolicy.MAX_LOGIN_ATTEMPTS_MAX}",
            cut.Markup
        );
        Assert.Empty(cut.FindAll("input"));
    }

    [Fact]
    public void Save_ShowsTheRefusal()
    {
        _platformService
            .Setup(x => x.UpdateSecuritySettingsAsync(It.IsAny<SecurityPolicy>()))
            .ReturnsAsync(
                new ModifyResult(
                    ModifyResultCode.ValidationError,
                    "Max Login Attempts is out of range"
                )
            );
        var cut = Render<PlatformSecuritySettings>();
        cut.WaitForAssertion(() => cut.FindAll("button").First(b => b.TextContent == "Edit"));

        cut.FindAll("button").First(b => b.TextContent == "Edit").Click();
        cut.FindAll("button").First(b => b.TextContent == "Save").Click();

        cut.WaitForAssertion(() =>
            Assert.Contains("Max Login Attempts is out of range", cut.Markup)
        );
    }
}
