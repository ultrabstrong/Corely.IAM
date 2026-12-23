using Bunit.TestDoubles;
using Corely.IAM.Accounts.Models;
using Corely.IAM.FederatedIdentities.Models;
using Corely.IAM.IdentityProviders.Enums;
using Corely.IAM.IdentityProviders.Models;
using Corely.IAM.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Services;
using Corely.IAM.Users.Models;
using Corely.IAM.Web.Components;
using Corely.IAM.Web.Components.Shared;
using Corely.IAM.Web.Services;
using Corely.IAM.Web.UnitTests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TestContext = Bunit.TestContext;

namespace Corely.IAM.Web.UnitTests.Pages;

public class ProfileTests : TestContext
{
    private readonly Mock<IBlazorUserContextAccessor> _mockUserContextAccessor = new();
    private readonly Mock<IRetrievalService> _mockRetrievalService = new();
    private readonly Mock<IModificationService> _mockModificationService = new();
    private readonly Mock<IFederatedIdentityService> _mockFederatedIdentityService = new();

    public ProfileTests()
    {
        Services.AddSingleton<IOperationScopes>(new InlineOperationScopes(Services));
        Services.AddSingleton<IIamWebLinks>(new FakeIamWebLinks());
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton(_mockUserContextAccessor.Object);
        Services.AddSingleton(_mockRetrievalService.Object);
        Services.AddSingleton(_mockModificationService.Object);
        Services.AddSingleton(new Mock<IDeregistrationService>().Object);
        Services.AddSingleton(new Mock<IMfaService>().Object);
        Services.AddSingleton(new Mock<IRegistrationService>().Object);
        _mockFederatedIdentityService
            .Setup(x => x.GetAuthMethodsAsync())
            .ReturnsAsync(
                new AuthMethodsResult(AuthMethodsResultCode.Success, string.Empty, true, [])
            );
        Services.AddSingleton(_mockFederatedIdentityService.Object);
        Services.AddSingleton<ILogger<EntityPageBase>>(NullLogger<EntityPageBase>.Instance);
        JSInterop.Mode = JSRuntimeMode.Loose;

        ComponentFactories.AddStub<Pagination>();
        ComponentFactories.AddStub<TotpSection>();
        ComponentFactories.AddStub<PasswordSection>();
        ComponentFactories.AddStub<LinkedIdentitiesSection>();
        ComponentFactories.AddStub<SessionsSection>();
    }

    private static IIamSymmetricEncryptionProvider SymmetricProvider(
        string description,
        int version
    )
    {
        var provider = new Mock<IIamSymmetricEncryptionProvider>();
        provider.Setup(x => x.ProviderName).Returns("AES");
        provider.Setup(x => x.Version).Returns(version);
        provider.Setup(x => x.ProviderDescription).Returns(description);
        return provider.Object;
    }

    [Fact]
    public void Profile_ShowsTheReloadedKey_AfterRotating()
    {
        var user = new User
        {
            Id = Guid.CreateVersion7(),
            Username = "self",
            Email = "self@test.com",
        };
        _mockUserContextAccessor
            .Setup(x => x.GetUserContextAsync())
            .ReturnsAsync(PageTestHelpers.CreateUserContext(user: user));
        _mockRetrievalService
            .Setup(x => x.GetUserAsync(user.Id, false))
            .ReturnsAsync(
                new RetrieveSingleResult<User>(RetrieveResultCode.Success, string.Empty, user, null)
            );
        _mockRetrievalService
            .SetupSequence(x => x.GetUserSymmetricEncryptionProviderAsync())
            .ReturnsAsync(
                new RetrieveSingleResult<IIamSymmetricEncryptionProvider>(
                    RetrieveResultCode.Success,
                    string.Empty,
                    SymmetricProvider("version one", 1),
                    null
                )
            )
            .ReturnsAsync(
                new RetrieveSingleResult<IIamSymmetricEncryptionProvider>(
                    RetrieveResultCode.Success,
                    string.Empty,
                    SymmetricProvider("version two", 2),
                    null
                )
            );
        _mockRetrievalService
            .Setup(x => x.GetUserAsymmetricEncryptionProviderAsync())
            .ReturnsAsync(
                new RetrieveSingleResult<IIamAsymmetricEncryptionProvider>(
                    RetrieveResultCode.Success,
                    string.Empty,
                    null,
                    null
                )
            );
        _mockRetrievalService
            .Setup(x => x.GetUserAsymmetricSignatureProviderAsync())
            .ReturnsAsync(
                new RetrieveSingleResult<IIamAsymmetricSignatureProvider>(
                    RetrieveResultCode.Success,
                    string.Empty,
                    null,
                    null
                )
            );
        _mockModificationService
            .Setup(x => x.RotateCurrentUserKeyAsync(KeyType.SymmetricEncryption))
            .ReturnsAsync(new ModifyResult(ModifyResultCode.Success, string.Empty));

        var cut = Render<Profile>();
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("version one", cut.Markup);
            Assert.Contains("Version 1", cut.Markup);
        });

        cut.FindAll("button").Single(b => b.TextContent == "Rotate key").Click();
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Rotate").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("version two", cut.Markup);
            Assert.Contains("Version 2", cut.Markup);
            Assert.DoesNotContain("version one", cut.Markup);
        });
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void DeleteUser_IsOfferedOnlyOutsideThePlatform_ForItsMembers(
        bool platformMember,
        bool offered
    )
    {
        var user = new User
        {
            Id = Guid.CreateVersion7(),
            Username = "self",
            Email = "self@test.com",
        };
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            AccountName = "Account",
            IsPlatformAccount = platformMember,
        };
        _mockUserContextAccessor
            .Setup(x => x.GetUserContextAsync())
            .ReturnsAsync(
                PageTestHelpers.CreateUserContext(user: user, availableAccounts: [account])
            );
        _mockRetrievalService
            .Setup(x => x.GetUserAsync(user.Id, false))
            .ReturnsAsync(
                new RetrieveSingleResult<User>(RetrieveResultCode.Success, string.Empty, user, null)
            );

        var cut = Render<Profile>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("self@test.com", cut.Markup);
            Assert.Equal(
                offered,
                cut.FindAll("button").Any(b => b.TextContent.Trim() == "Delete User")
            );
        });
    }

    private User SetUpConfirmedUser(ModifyResultCode saveResult)
    {
        var user = new User
        {
            Id = Guid.CreateVersion7(),
            Username = "self",
            Email = "self@test.com",
            EmailVerifiedUtc = DateTime.UnixEpoch,
        };
        _mockUserContextAccessor
            .Setup(x => x.GetUserContextAsync())
            .ReturnsAsync(PageTestHelpers.CreateUserContext(user: user));
        _mockRetrievalService
            .Setup(x => x.GetUserAsync(user.Id, false))
            .ReturnsAsync(
                new RetrieveSingleResult<User>(RetrieveResultCode.Success, string.Empty, user, null)
            );
        _mockRetrievalService
            .Setup(x => x.GetUserSymmetricEncryptionProviderAsync())
            .ReturnsAsync(
                new RetrieveSingleResult<IIamSymmetricEncryptionProvider>(
                    RetrieveResultCode.NotFoundError,
                    string.Empty,
                    null,
                    null
                )
            );
        _mockRetrievalService
            .Setup(x => x.GetUserAsymmetricEncryptionProviderAsync())
            .ReturnsAsync(
                new RetrieveSingleResult<IIamAsymmetricEncryptionProvider>(
                    RetrieveResultCode.NotFoundError,
                    string.Empty,
                    null,
                    null
                )
            );
        _mockRetrievalService
            .Setup(x => x.GetUserAsymmetricSignatureProviderAsync())
            .ReturnsAsync(
                new RetrieveSingleResult<IIamAsymmetricSignatureProvider>(
                    RetrieveResultCode.NotFoundError,
                    string.Empty,
                    null,
                    null
                )
            );
        _mockModificationService
            .Setup(x => x.ModifyUserAsync(It.IsAny<UpdateUserRequest>()))
            .ReturnsAsync(new ModifyResult(saveResult, "refused"));
        return user;
    }

    private void SetUpNoPassword()
    {
        _mockFederatedIdentityService
            .Setup(x => x.GetAuthMethodsAsync())
            .ReturnsAsync(
                new AuthMethodsResult(
                    AuthMethodsResultCode.Success,
                    string.Empty,
                    false,
                    [new(IdentityProviderType.Google, "self@test.com", DateTime.UnixEpoch)]
                )
            );
        var signInService = new Mock<IFederatedSignInService>();
        signInService
            .Setup(x => x.ListIdentityProvidersAsync())
            .ReturnsAsync([
                new(IdentityProviderType.Google, "Google", true),
                new(IdentityProviderType.Microsoft, "Microsoft", true),
            ]);
        Services.AddSingleton(signInService.Object);
    }

    private static void ClickButton(IRenderedComponent<Profile> cut, string text) =>
        cut.FindAll("button").Single(b => b.TextContent.Trim() == text).Click();

    private IRenderedComponent<Profile> RenderEditing()
    {
        var cut = Render<Profile>();
        cut.WaitForAssertion(() => Assert.Contains("self@test.com", cut.Markup));
        ClickButton(cut, "Edit");
        return cut;
    }

    [Fact]
    public void ChangingTheUsername_AsksForNoProof()
    {
        SetUpConfirmedUser(ModifyResultCode.Success);
        var cut = RenderEditing();

        cut.Find("input[type=text]").Change("renamed");
        Assert.Empty(cut.FindComponents<SecondFactorInput>());
        ClickButton(cut, "Save");

        _mockModificationService.Verify(x =>
            x.ModifyUserAsync(
                It.Is<UpdateUserRequest>(r => r.Username == "renamed" && r.Proof == null)
            )
        );
    }

    [Fact]
    public void ChangingTheEmail_SendsTheProof_AndKeepsTheOldEmailUntilConfirmed()
    {
        SetUpConfirmedUser(ModifyResultCode.EmailConfirmationPending);
        var cut = RenderEditing();

        cut.Find("input[type=email]").Input("new@test.com");
        cut.FindComponent<PasswordInput>()
            .InvokeAsync(() =>
                cut.FindComponent<PasswordInput>().Instance.ValueChanged.InvokeAsync("secret")
            );
        cut.FindComponent<SecondFactorInput>()
            .InvokeAsync(() =>
                cut.FindComponent<SecondFactorInput>().Instance.CodeChanged.InvokeAsync(" 123456 ")
            );
        ClickButton(cut, "Save");

        _mockModificationService.Verify(x =>
            x.ModifyUserAsync(
                It.Is<UpdateUserRequest>(r =>
                    r.Email == "new@test.com"
                    && r.Proof!.CurrentPassword == "secret"
                    && r.Proof.SecondFactor.Code == "123456"
                )
            )
        );
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("A link is on its way to new@test.com", cut.Markup);
            Assert.Contains(
                "self@test.com",
                cut.FindAll(".prop-value.cell-sub").Single().TextContent
            );
            Assert.Contains("Confirmed", cut.Markup);
        });
    }

    [Fact]
    public void ARefusedEmailChange_ShowsWhy_AndKeepsEditing()
    {
        SetUpConfirmedUser(ModifyResultCode.InvalidCurrentPasswordError);
        var cut = RenderEditing();

        cut.Find("input[type=email]").Input("new@test.com");
        ClickButton(cut, "Save");

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("refused", cut.Markup);
            Assert.NotNull(cut.Find("input[type=email]"));
        });
    }

    [Fact]
    public void WithNoPassword_TheUserSignsInAgain_WithALinkedProviderOnly()
    {
        SetUpConfirmedUser(ModifyResultCode.Success);
        SetUpNoPassword();
        var cut = RenderEditing();

        Assert.Empty(cut.FindComponents<PasswordInput>());
        cut.FindComponent<IdentityProviderButton>().Find("button").Click();

        var target = Uri.UnescapeDataString(Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Contains("google", target, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("reauthenticate", target, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"{Profile.EMAIL_CHANGE_PROVED_QUERY_KEY}=1", target);
    }

    [Fact]
    public void BackFromSigningInAgain_TheEmailCanBeChanged()
    {
        SetUpConfirmedUser(ModifyResultCode.Success);
        SetUpNoPassword();
        Services
            .GetRequiredService<NavigationManager>()
            .NavigateTo($"/profile?{Profile.EMAIL_CHANGE_PROVED_QUERY_KEY}=1");

        var cut = Render<Profile>();
        cut.WaitForAssertion(() => Assert.Contains("You signed in again", cut.Markup));
        cut.Find("input[type=email]").Input("new@test.com");

        Assert.Single(cut.FindComponents<SecondFactorInput>());
        ClickButton(cut, "Save");
        _mockModificationService.Verify(x =>
            x.ModifyUserAsync(
                It.Is<UpdateUserRequest>(r => r.Email == "new@test.com" && r.Proof != null)
            )
        );
    }
}
