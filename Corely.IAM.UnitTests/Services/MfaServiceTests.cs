using Corely.IAM.Accounts.Models;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Passkeys.Processors;
using Corely.IAM.RecoveryCodes.Models;
using Corely.IAM.RecoveryCodes.Processors;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Services;
using Corely.IAM.TotpAuths.Models;
using Corely.IAM.TotpAuths.Processors;
using Corely.IAM.Users.Enums;
using Corely.IAM.Users.Models;
using Corely.IAM.Users.Providers;
using Corely.IAM.Validators;

namespace Corely.IAM.UnitTests.Services;

public class MfaServiceTests
{
    private readonly Mock<IAuthenticationProvider> _mockAuthenticationProvider = new();
    private readonly Guid _userId = Guid.CreateVersion7();
    private readonly Guid _tokenId = Guid.CreateVersion7();
    private readonly Mock<ITotpAuthProcessor> _totpAuthProcessorMock = new();
    private readonly Mock<IPasskeyProcessor> _passkeyProcessorMock = new();
    private readonly Mock<IRecoveryCodeProcessor> _recoveryCodeProcessorMock = new();
    private readonly Mock<ISecondFactorProvider> _secondFactorProviderMock = new();
    private readonly Mock<IUserContextProvider> _userContextProviderMock = new();
    private readonly Mock<IReauthenticationProvider> _reauthenticationProviderMock = new();
    private readonly SecurityOptions _securityOptions = new()
    {
        PasskeyRelyingPartyId = "example.com",
        PasskeyRelyingPartyName = "Example",
    };
    private readonly MfaService _service;

    public MfaServiceTests()
    {
        var serviceFactory = new ServiceFactory();
        _userContextProviderMock
            .Setup(x => x.GetUserContext())
            .Returns(
                new UserContext(
                    new User { Id = _userId, Email = "user@test.com" },
                    new Account { Id = Guid.CreateVersion7() },
                    "device-1",
                    [],
                    _tokenId
                )
            );
        SetFactors(SecondFactors.None);
        SetProof(ReauthenticationResult.Succeeded);

        _service = new MfaService(
            _totpAuthProcessorMock.Object,
            _passkeyProcessorMock.Object,
            _recoveryCodeProcessorMock.Object,
            _secondFactorProviderMock.Object,
            FixedSecurityPolicyProvider.From(_securityOptions),
            _userContextProviderMock.Object,
            serviceFactory.GetRequiredService<IValidationProvider>(),
            _mockAuthenticationProvider.Object,
            _reauthenticationProviderMock.Object
        );
    }

    private void SetProof(ReauthenticationResult result) =>
        _reauthenticationProviderMock
            .Setup(x => x.VerifySecondFactorAsync(_userId, It.IsAny<SecondFactorProof>()))
            .ReturnsAsync(result);

    [Theory]
    [InlineData(
        ReauthenticationResultCode.SecondFactorRequiredError,
        EnableTotpResultCode.SecondFactorRequiredError
    )]
    [InlineData(
        ReauthenticationResultCode.InvalidSecondFactorError,
        EnableTotpResultCode.InvalidSecondFactorError
    )]
    public async Task EnableTotpAsync_StartsNothing_WithoutProofOfTheOtherFactor(
        Enum proofCode,
        EnableTotpResultCode expected
    )
    {
        SetFactors(new SecondFactors(false, true, null));
        SetProof(new ReauthenticationResult((ReauthenticationResultCode)proofCode, "no"));

        var result = await _service.EnableTotpAsync(new EnableTotpRequest("bad"));

        Assert.Equal(expected, result.ResultCode);
        Assert.Null(result.Secret);
        _totpAuthProcessorMock.Verify(
            x => x.EnableTotpAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>()),
            Times.Never
        );
    }

    [Fact]
    public async Task EnableTotpAsync_ChecksTheProofItWasGiven()
    {
        var assertion = new PasskeyAssertion("cred", "data", "client", "sig", null);
        _totpAuthProcessorMock
            .Setup(x => x.EnableTotpAsync(_userId, It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(
                new EnableTotpResult(
                    EnableTotpResultCode.AlreadyEnabledError,
                    "on",
                    null,
                    null,
                    null
                )
            );

        await _service.EnableTotpAsync(new EnableTotpRequest("123456", assertion));

        _reauthenticationProviderMock.Verify(x =>
            x.VerifySecondFactorAsync(_userId, new SecondFactorProof("123456", assertion))
        );
    }

    [Theory]
    [InlineData(
        ReauthenticationResultCode.SecondFactorRequiredError,
        RegenerateRecoveryCodesResultCode.SecondFactorRequiredError
    )]
    [InlineData(
        ReauthenticationResultCode.InvalidSecondFactorError,
        RegenerateRecoveryCodesResultCode.InvalidSecondFactorError
    )]
    public async Task RegenerateRecoveryCodesAsync_IssuesNothing_WithoutProof(
        Enum proofCode,
        RegenerateRecoveryCodesResultCode expected
    )
    {
        SetFactors(new SecondFactors(true, false, null));
        SetProof(new ReauthenticationResult((ReauthenticationResultCode)proofCode, "no"));

        var result = await _service.RegenerateRecoveryCodesAsync(
            new RegenerateRecoveryCodesRequest("bad")
        );

        Assert.Equal(expected, result.ResultCode);
        Assert.Null(result.RecoveryCodes);
        _recoveryCodeProcessorMock.Verify(
            x => x.IssueRecoveryCodesAsync(It.IsAny<Guid>()),
            Times.Never
        );
        _mockAuthenticationProvider.Verify(
            x => x.RevokeAllUserAuthTokensAsync(It.IsAny<Guid>(), It.IsAny<Guid?>()),
            Times.Never
        );
    }

    private void SetFactors(SecondFactors factors) =>
        _secondFactorProviderMock
            .Setup(x => x.GetSecondFactorsAsync(_userId))
            .ReturnsAsync(factors);

    [Fact]
    public async Task EnableTotpAsync_AddsTheRecoveryCodesIssuedForTheFirstSecondFactor()
    {
        _totpAuthProcessorMock
            .Setup(x => x.EnableTotpAsync(_userId, "Corely.IAM", "user@test.com"))
            .ReturnsAsync(
                new EnableTotpResult(
                    EnableTotpResultCode.Success,
                    string.Empty,
                    "secret",
                    "setup-uri",
                    null
                )
            );
        _secondFactorProviderMock
            .Setup(x => x.IssueRecoveryCodesIfFirstAsync(_userId, SecondFactors.None))
            .ReturnsAsync(["ABCD-EFGH"]);

        var result = await _service.EnableTotpAsync(new EnableTotpRequest());

        Assert.Equal(EnableTotpResultCode.Success, result.ResultCode);
        Assert.Equal("secret", result.Secret);
        Assert.Equal(["ABCD-EFGH"], result.RecoveryCodes!);
    }

    [Fact]
    public async Task EnableTotpAsync_IssuesNoCodes_WhenItFails()
    {
        _totpAuthProcessorMock
            .Setup(x => x.EnableTotpAsync(_userId, It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(
                new EnableTotpResult(
                    EnableTotpResultCode.AlreadyEnabledError,
                    "enabled",
                    null,
                    null,
                    null
                )
            );

        var result = await _service.EnableTotpAsync(new EnableTotpRequest());

        Assert.Equal(EnableTotpResultCode.AlreadyEnabledError, result.ResultCode);
        _secondFactorProviderMock.Verify(
            x => x.IssueRecoveryCodesIfFirstAsync(It.IsAny<Guid>(), It.IsAny<SecondFactors>()),
            Times.Never
        );
    }

    [Fact]
    public async Task ConfirmTotpAsync_ReturnsInvalidCodeError_WhenRequestInvalid()
    {
        var result = await _service.ConfirmTotpAsync(new ConfirmTotpRequest(string.Empty));

        Assert.Equal(ConfirmTotpResultCode.InvalidCodeError, result.ResultCode);
        _totpAuthProcessorMock.Verify(
            x => x.ConfirmTotpAsync(It.IsAny<Guid>(), It.IsAny<string>()),
            Times.Never
        );
    }

    [Fact]
    public async Task ConfirmTotpAsync_DelegatesToProcessor_WhenRequestValid()
    {
        var expected = new ConfirmTotpResult(ConfirmTotpResultCode.Success, string.Empty);
        _totpAuthProcessorMock
            .Setup(x => x.ConfirmTotpAsync(_userId, "123456"))
            .ReturnsAsync(expected);

        var result = await _service.ConfirmTotpAsync(new ConfirmTotpRequest("123456"));

        Assert.Equal(expected, result);
        _mockAuthenticationProvider.Verify(
            x => x.RevokeAllUserAuthTokensAsync(_userId, _tokenId),
            Times.Once
        );
    }

    [Fact]
    public async Task DisableTotpAsync_ReturnsInvalidCodeError_WhenRequestInvalid()
    {
        var result = await _service.DisableTotpAsync(new DisableTotpRequest(string.Empty));

        Assert.Equal(DisableTotpResultCode.InvalidCodeError, result.ResultCode);
        _totpAuthProcessorMock.Verify(
            x => x.DisableTotpAsync(It.IsAny<Guid>(), It.IsAny<string>()),
            Times.Never
        );
    }

    [Fact]
    public async Task DisableTotpAsync_SettlesTheOtherFactors_AndEndsOtherSessions()
    {
        _totpAuthProcessorMock
            .Setup(x => x.DisableTotpAsync(_userId, "123456"))
            .ReturnsAsync(new DisableTotpResult(DisableTotpResultCode.Success, string.Empty));

        var result = await _service.DisableTotpAsync(new DisableTotpRequest("123456"));

        Assert.Equal(DisableTotpResultCode.Success, result.ResultCode);
        _secondFactorProviderMock.Verify(x => x.SettleAfterRemovalAsync(_userId), Times.Once);
        _mockAuthenticationProvider.Verify(
            x => x.RevokeAllUserAuthTokensAsync(_userId, _tokenId),
            Times.Once
        );
    }

    [Fact]
    public async Task DisableTotpAsync_ChangesNothingElse_WhenTheCodeIsWrong()
    {
        _totpAuthProcessorMock
            .Setup(x => x.DisableTotpAsync(_userId, "123456"))
            .ReturnsAsync(new DisableTotpResult(DisableTotpResultCode.InvalidCodeError, "bad"));

        await _service.DisableTotpAsync(new DisableTotpRequest("123456"));

        _secondFactorProviderMock.Verify(
            x => x.SettleAfterRemovalAsync(It.IsAny<Guid>()),
            Times.Never
        );
        _mockAuthenticationProvider.Verify(
            x => x.RevokeAllUserAuthTokensAsync(It.IsAny<Guid>(), It.IsAny<Guid?>()),
            Times.Never
        );
    }

    [Fact]
    public async Task RegenerateRecoveryCodesAsync_IssuesNewCodes_WhenASecondFactorIsOn()
    {
        SetFactors(new SecondFactors(false, true, null));
        _recoveryCodeProcessorMock
            .Setup(x => x.IssueRecoveryCodesAsync(_userId))
            .ReturnsAsync(["ABCD-EFGH"]);

        var result = await _service.RegenerateRecoveryCodesAsync(
            new RegenerateRecoveryCodesRequest()
        );

        Assert.Equal(RegenerateRecoveryCodesResultCode.Success, result.ResultCode);
        Assert.Equal(["ABCD-EFGH"], result.RecoveryCodes!);
        _mockAuthenticationProvider.Verify(
            x => x.RevokeAllUserAuthTokensAsync(_userId, _tokenId),
            Times.Once
        );
    }

    [Fact]
    public async Task RegenerateRecoveryCodesAsync_Refuses_WithoutASecondFactor()
    {
        var result = await _service.RegenerateRecoveryCodesAsync(
            new RegenerateRecoveryCodesRequest()
        );

        Assert.Equal(RegenerateRecoveryCodesResultCode.NoSecondFactorError, result.ResultCode);
        _recoveryCodeProcessorMock.Verify(
            x => x.IssueRecoveryCodesAsync(It.IsAny<Guid>()),
            Times.Never
        );
    }

    [Fact]
    public async Task GetSecondFactorStatusAsync_ReportsEveryFactor()
    {
        SetFactors(new SecondFactors(true, true, SecondFactor.Totp));
        _passkeyProcessorMock.Setup(x => x.CountPasskeysAsync(_userId)).ReturnsAsync(2);
        _recoveryCodeProcessorMock
            .Setup(x => x.CountRemainingRecoveryCodesAsync(_userId))
            .ReturnsAsync(7);

        var result = await _service.GetSecondFactorStatusAsync();

        Assert.Equal(
            new SecondFactorStatusResult(
                SecondFactorStatusResultCode.Success,
                string.Empty,
                true,
                2,
                SecondFactor.Totp,
                7,
                true
            ),
            result
        );
    }

    [Fact]
    public async Task ModifyPreferredSecondFactorAsync_Saves_WhenTheUserHasBoth()
    {
        SetFactors(new SecondFactors(true, true, null));

        var result = await _service.ModifyPreferredSecondFactorAsync(
            new UpdatePreferredSecondFactorRequest(SecondFactor.Totp)
        );

        Assert.Equal(ModifyResultCode.Success, result.ResultCode);
        _secondFactorProviderMock.Verify(
            x => x.SetPreferredSecondFactorAsync(_userId, SecondFactor.Totp),
            Times.Once
        );
    }

    [Fact]
    public async Task ModifyPreferredSecondFactorAsync_Refuses_WhenTheUserHasOnlyOne()
    {
        SetFactors(new SecondFactors(true, false, null));

        var result = await _service.ModifyPreferredSecondFactorAsync(
            new UpdatePreferredSecondFactorRequest(SecondFactor.Passkey)
        );

        Assert.Equal(ModifyResultCode.ValidationError, result.ResultCode);
        _secondFactorProviderMock.Verify(
            x => x.SetPreferredSecondFactorAsync(It.IsAny<Guid>(), It.IsAny<SecondFactor?>()),
            Times.Never
        );
    }

    [Fact]
    public async Task StartPasskeyReauthenticationAsync_StartsAReauthenticationChallenge()
    {
        var expected = new StartPasskeyVerificationResult(
            StartPasskeyVerificationResultCode.Success,
            string.Empty,
            "{}"
        );
        _passkeyProcessorMock
            .Setup(x =>
                x.StartPasskeyVerificationAsync(
                    _userId,
                    PasskeyChallengePurpose.Reauthenticate,
                    null
                )
            )
            .ReturnsAsync(expected);

        var result = await _service.StartPasskeyReauthenticationAsync();

        Assert.Equal(expected, result);
    }
}
