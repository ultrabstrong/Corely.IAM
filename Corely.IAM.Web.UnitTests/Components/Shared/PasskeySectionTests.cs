using Corely.IAM.Models;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Services;
using Corely.IAM.Users.Enums;
using Corely.IAM.Users.Models;
using Corely.IAM.Web.Components.Shared;
using Corely.IAM.Web.Services;
using Corely.IAM.Web.UnitTests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using TestContext = Bunit.TestContext;

namespace Corely.IAM.Web.UnitTests.Components.Shared;

public class PasskeySectionTests : TestContext
{
    private const string NOT_AVAILABLE = "New passkeys cannot be added on this site right now";
    private const string ADD = "Add a Passkey";

    private readonly Mock<IMfaService> _mfaService = new();
    private readonly Mock<IRetrievalService> _retrievalService = new();
    private readonly Mock<IRegistrationService> _registrationService = new();
    private readonly Mock<IModificationService> _modificationService = new();
    private readonly Mock<IDeregistrationService> _deregistrationService = new();
    private readonly PasskeyAttestation _attestation = new(
        "cred",
        "key",
        -7,
        "data",
        "client",
        ["internal"]
    );
    private readonly Passkey _passkey = new(
        Guid.CreateVersion7(),
        "Work laptop",
        new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        null,
        true
    );

    public PasskeySectionTests()
    {
        Services.AddSingleton<IOperationScopes>(new InlineOperationScopes(Services));
        Services.AddSingleton(_mfaService.Object);
        Services.AddSingleton(_retrievalService.Object);
        Services.AddSingleton(_registrationService.Object);
        Services.AddSingleton(_modificationService.Object);
        Services.AddSingleton(_deregistrationService.Object);
        Services.AddSingleton(new Mock<IBlazorUserContextAccessor>().Object);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private void Arrange(bool totp, bool available, params Passkey[] passkeys)
    {
        _mfaService
            .Setup(x => x.GetSecondFactorStatusAsync())
            .ReturnsAsync(
                new SecondFactorStatusResult(
                    SecondFactorStatusResultCode.Success,
                    string.Empty,
                    totp,
                    passkeys.Length,
                    null,
                    passkeys.Length > 0 || totp ? 10 : 0,
                    available
                )
            );
        _retrievalService
            .Setup(x => x.ListPasskeysAsync())
            .ReturnsAsync(
                new RetrieveSingleResult<List<Passkey>>(
                    RetrieveResultCode.Success,
                    string.Empty,
                    [.. passkeys],
                    null
                )
            );
    }

    private void ArrangeStart(
        StartPasskeyRegistrationResultCode resultCode = StartPasskeyRegistrationResultCode.Success,
        string message = ""
    ) =>
        _registrationService
            .Setup(x =>
                x.StartPasskeyRegistrationAsync(It.IsAny<StartPasskeyRegistrationRequest>())
            )
            .ReturnsAsync(new StartPasskeyRegistrationResult(resultCode, message, "{}"));

    private void ArrangeBrowserCreates() =>
        JSInterop
            .SetupModule(SecondFactorInput.PASSKEY_SCRIPT)
            .Setup<PasskeyAttestation>("create", _ => true)
            .SetResult(_attestation);

    private void ArrangeRegister(params string[] recoveryCodes) =>
        _registrationService
            .Setup(x => x.RegisterPasskeyAsync(It.IsAny<RegisterPasskeyRequest>()))
            .ReturnsAsync(
                new RegisterPasskeyResult(
                    RegisterPasskeyResultCode.Success,
                    string.Empty,
                    Guid.CreateVersion7(),
                    recoveryCodes.Length > 0 ? recoveryCodes : null
                )
            );

    private static void Click(IRenderedComponent<PasskeySection> cut, string text) =>
        cut.FindAll("button").First(b => b.TextContent.Trim() == text).Click();

    private static void Prove(IRenderedComponent<PasskeySection> cut, string code, string confirm)
    {
        cut.Find(".modal input[autocomplete=one-time-code]").Change(code);
        cut.FindAll(".modal button").Single(b => b.TextContent.Trim() == confirm).Click();
    }

    [Fact]
    public void Section_IsHidden_WhenPasskeysAreOffAndTheUserHasNone()
    {
        Arrange(totp: true, available: false);

        var cut = Render<PasskeySection>();

        Assert.DoesNotContain("Passkeys", cut.Markup);
    }

    [Fact]
    public void Section_ListsPasskeys_AndSaysNoneCanBeAdded_WhenPasskeysAreOff()
    {
        Arrange(totp: false, available: false, _passkey);

        var cut = Render<PasskeySection>();

        Assert.Contains("Work laptop", cut.Markup);
        Assert.Contains(NOT_AVAILABLE, cut.Markup);
        Assert.DoesNotContain(ADD, cut.Markup);
    }

    [Fact]
    public void Section_OffersToAddAPasskey_WithNothingElseToFillIn()
    {
        Arrange(totp: true, available: true);

        var cut = Render<PasskeySection>();

        Assert.Contains(ADD, cut.Markup);
        Assert.Empty(cut.FindAll("input"));
        Assert.Empty(cut.FindAll(".modal"));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void PreferredFactor_IsOffered_OnlyWithBothFactors(bool totp, bool offered)
    {
        Arrange(totp, available: true, _passkey);

        var cut = Render<PasskeySection>();

        Assert.Equal(offered, cut.FindAll("#preferred-second-factor").Count == 1);
    }

    [Fact]
    public void PreferredFactor_SavesTheChoice()
    {
        Arrange(totp: true, available: true, _passkey);
        _mfaService
            .Setup(x =>
                x.ModifyPreferredSecondFactorAsync(It.IsAny<UpdatePreferredSecondFactorRequest>())
            )
            .ReturnsAsync(new ModifyResult(ModifyResultCode.Success, string.Empty));
        var cut = Render<PasskeySection>();

        cut.Find("#preferred-second-factor").Change(SecondFactor.Totp.ToString());

        _mfaService.Verify(x =>
            x.ModifyPreferredSecondFactorAsync(
                new UpdatePreferredSecondFactorRequest(SecondFactor.Totp)
            )
        );
    }

    [Fact]
    public void Add_GoesStraightToTheBrowser_ForTheFirstSecondFactor_AndHandsOnTheRecoveryCodes()
    {
        Arrange(totp: false, available: true);
        ArrangeStart();
        ArrangeBrowserCreates();
        ArrangeRegister("AAAA-BBBB", "CCCC-DDDD");
        string[]? issued = null;
        var cut = Render<PasskeySection>(p =>
            p.Add(x => x.OnRecoveryCodesIssued, (string[] codes) => issued = codes)
        );

        Click(cut, ADD);

        Assert.Empty(cut.FindAll(".modal"));
        cut.WaitForAssertion(() => Assert.Equal(["AAAA-BBBB", "CCCC-DDDD"], issued));
        _registrationService.Verify(x =>
            x.StartPasskeyRegistrationAsync(new StartPasskeyRegistrationRequest(null, null))
        );
        _registrationService.Verify(x =>
            x.RegisterPasskeyAsync(new RegisterPasskeyRequest(_attestation, null))
        );
        Assert.DoesNotContain("AAAA-BBBB", cut.Markup);
        Assert.Contains("Rename it from its row", cut.Markup);
    }

    [Fact]
    public void Add_AsksForTheExistingFactorInAModal_ThenGoesOnWithIt()
    {
        Arrange(totp: true, available: true);
        ArrangeStart();
        ArrangeBrowserCreates();
        ArrangeRegister();
        var cut = Render<PasskeySection>();

        Click(cut, ADD);
        Assert.Single(cut.FindAll(".modal"));
        _registrationService.Verify(
            x => x.StartPasskeyRegistrationAsync(It.IsAny<StartPasskeyRegistrationRequest>()),
            Times.Never
        );

        Prove(cut, " 123456 ", "Continue");

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".modal")));
        _registrationService.Verify(x =>
            x.StartPasskeyRegistrationAsync(new StartPasskeyRegistrationRequest("123456", null))
        );
        _registrationService.Verify(x =>
            x.RegisterPasskeyAsync(new RegisterPasskeyRequest(_attestation, null))
        );
    }

    [Fact]
    public void Add_KeepsTheModalOpenWithTheReason_ForAWrongCode_AndNeverPromptsTheBrowser()
    {
        Arrange(totp: true, available: true);
        ArrangeStart(
            StartPasskeyRegistrationResultCode.InvalidSecondFactorError,
            "Invalid second factor"
        );
        var cut = Render<PasskeySection>();

        Click(cut, ADD);
        Prove(cut, "000000", "Continue");

        cut.WaitForAssertion(() =>
            Assert.Contains("Invalid second factor", cut.Find(".modal").TextContent)
        );
        Assert.DoesNotContain(JSInterop.Invocations, i => i.Identifier == "create");
        _registrationService.Verify(
            x => x.RegisterPasskeyAsync(It.IsAny<RegisterPasskeyRequest>()),
            Times.Never
        );
    }

    [Fact]
    public void Add_CanBeCancelledFromTheModal()
    {
        Arrange(totp: true, available: true);
        var cut = Render<PasskeySection>();

        Click(cut, ADD);
        cut.FindAll(".modal button").Single(b => b.TextContent.Trim() == "Cancel").Click();

        Assert.Empty(cut.FindAll(".modal"));
        _registrationService.Verify(
            x => x.StartPasskeyRegistrationAsync(It.IsAny<StartPasskeyRegistrationRequest>()),
            Times.Never
        );
    }

    [Fact]
    public void Add_SaysSo_WhenTheBrowserCreatesNothing()
    {
        Arrange(totp: false, available: true);
        ArrangeStart();
        JSInterop
            .SetupModule(SecondFactorInput.PASSKEY_SCRIPT)
            .Setup<PasskeyAttestation>("create", _ => true)
            .SetException(new JSException("cancelled"));
        var cut = Render<PasskeySection>();

        Click(cut, ADD);

        cut.WaitForAssertion(() => Assert.Contains("The passkey was not created", cut.Markup));
        _registrationService.Verify(
            x => x.RegisterPasskeyAsync(It.IsAny<RegisterPasskeyRequest>()),
            Times.Never
        );
    }

    [Fact]
    public void Rename_SavesTheNewName()
    {
        Arrange(totp: false, available: true, _passkey);
        _modificationService
            .Setup(x => x.ModifyPasskeyAsync(It.IsAny<UpdatePasskeyRequest>()))
            .ReturnsAsync(new ModifyResult(ModifyResultCode.Success, string.Empty));
        var cut = Render<PasskeySection>();

        cut.Find("button[title=Rename]").Click();
        cut.Find("#passkey-rename").Change("Phone");
        Click(cut, "Save");

        _modificationService.Verify(x =>
            x.ModifyPasskeyAsync(new UpdatePasskeyRequest(_passkey.Id, "Phone"))
        );
    }

    [Fact]
    public void Remove_AsksInAModal_AndDeregistersWithTheTrimmedCode()
    {
        Arrange(totp: true, available: true, _passkey);
        _deregistrationService
            .Setup(x => x.DeregisterPasskeyAsync(It.IsAny<DeregisterPasskeyRequest>()))
            .ReturnsAsync(
                new DeregisterPasskeyResult(DeregisterPasskeyResultCode.Success, string.Empty)
            );
        var cut = Render<PasskeySection>();

        cut.Find("button[title=Remove]").Click();
        Assert.Contains("Work laptop", cut.Find(".modal").TextContent);
        Prove(cut, " 123456 ", "Remove");

        _deregistrationService.Verify(x =>
            x.DeregisterPasskeyAsync(new DeregisterPasskeyRequest(_passkey.Id, "123456", null))
        );
        cut.WaitForAssertion(() =>
        {
            Assert.Empty(cut.FindAll(".modal"));
            Assert.Contains("Passkey removed.", cut.Markup);
        });
    }

    [Fact]
    public void Remove_KeepsTheModalOpen_ForAWrongCode()
    {
        Arrange(totp: true, available: true, _passkey);
        _deregistrationService
            .Setup(x => x.DeregisterPasskeyAsync(It.IsAny<DeregisterPasskeyRequest>()))
            .ReturnsAsync(
                new DeregisterPasskeyResult(
                    DeregisterPasskeyResultCode.InvalidSecondFactorError,
                    "Invalid second factor"
                )
            );
        var cut = Render<PasskeySection>();

        cut.Find("button[title=Remove]").Click();
        Prove(cut, "000000", "Remove");

        cut.WaitForAssertion(() =>
            Assert.Contains("Invalid second factor", cut.Find(".modal").TextContent)
        );
        Assert.DoesNotContain("Passkey removed.", cut.Markup);
    }
}
