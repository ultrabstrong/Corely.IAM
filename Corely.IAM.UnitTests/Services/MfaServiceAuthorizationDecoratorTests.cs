using Corely.IAM.Models;
using Corely.IAM.RecoveryCodes.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Services;
using Corely.IAM.TotpAuths.Models;
using Corely.IAM.Users.Enums;
using Corely.IAM.Users.Models;

namespace Corely.IAM.UnitTests.Services;

public class MfaServiceAuthorizationDecoratorTests
{
    private readonly Mock<IMfaService> _mockInnerService = new();
    private readonly Mock<IAuthorizationProvider> _mockAuthorizationProvider = new();
    private readonly MfaServiceAuthorizationDecorator _decorator;

    public MfaServiceAuthorizationDecoratorTests()
    {
        _decorator = new MfaServiceAuthorizationDecorator(
            _mockInnerService.Object,
            _mockAuthorizationProvider.Object
        );
    }

    #region EnableTotpAsync

    [Fact]
    public async Task EnableTotp_DelegatesToInner_WhenHasUserContext()
    {
        var expectedResult = new EnableTotpResult(
            EnableTotpResultCode.Success,
            "",
            "secret",
            "qrCode",
            ["code1"]
        );
        _mockAuthorizationProvider.Setup(x => x.IsNonSystemUserContext()).Returns(true);
        _mockInnerService
            .Setup(x => x.EnableTotpAsync(It.IsAny<EnableTotpRequest>()))
            .ReturnsAsync(expectedResult);

        var result = await _decorator.EnableTotpAsync(new EnableTotpRequest());

        Assert.Equal(expectedResult, result);
        _mockInnerService.Verify(x => x.EnableTotpAsync(It.IsAny<EnableTotpRequest>()), Times.Once);
    }

    [Fact]
    public async Task EnableTotp_ReturnsUnauthorized_WhenNoUserContext()
    {
        _mockAuthorizationProvider.Setup(x => x.IsNonSystemUserContext()).Returns(false);

        var result = await _decorator.EnableTotpAsync(new EnableTotpRequest());

        Assert.Equal(EnableTotpResultCode.UnauthorizedError, result.ResultCode);
        _mockInnerService.Verify(
            x => x.EnableTotpAsync(It.IsAny<EnableTotpRequest>()),
            Times.Never
        );
    }

    #endregion

    #region ConfirmTotpAsync

    [Fact]
    public async Task ConfirmTotp_DelegatesToInner_WhenHasUserContext()
    {
        var request = new ConfirmTotpRequest("123456");
        var expectedResult = new ConfirmTotpResult(ConfirmTotpResultCode.Success, "");
        _mockAuthorizationProvider.Setup(x => x.IsNonSystemUserContext()).Returns(true);
        _mockInnerService.Setup(x => x.ConfirmTotpAsync(request)).ReturnsAsync(expectedResult);

        var result = await _decorator.ConfirmTotpAsync(request);

        Assert.Equal(expectedResult, result);
        _mockInnerService.Verify(x => x.ConfirmTotpAsync(request), Times.Once);
    }

    [Fact]
    public async Task ConfirmTotp_ReturnsUnauthorized_WhenNoUserContext()
    {
        var request = new ConfirmTotpRequest("123456");
        _mockAuthorizationProvider.Setup(x => x.IsNonSystemUserContext()).Returns(false);

        var result = await _decorator.ConfirmTotpAsync(request);

        Assert.Equal(ConfirmTotpResultCode.UnauthorizedError, result.ResultCode);
        _mockInnerService.Verify(
            x => x.ConfirmTotpAsync(It.IsAny<ConfirmTotpRequest>()),
            Times.Never
        );
    }

    #endregion

    #region DisableTotpAsync

    [Fact]
    public async Task DisableTotp_DelegatesToInner_WhenHasUserContext()
    {
        var request = new DisableTotpRequest("123456");
        var expectedResult = new DisableTotpResult(DisableTotpResultCode.Success, "");
        _mockAuthorizationProvider.Setup(x => x.IsNonSystemUserContext()).Returns(true);
        _mockInnerService.Setup(x => x.DisableTotpAsync(request)).ReturnsAsync(expectedResult);

        var result = await _decorator.DisableTotpAsync(request);

        Assert.Equal(expectedResult, result);
        _mockInnerService.Verify(x => x.DisableTotpAsync(request), Times.Once);
    }

    [Fact]
    public async Task DisableTotp_ReturnsUnauthorized_WhenNoUserContext()
    {
        var request = new DisableTotpRequest("123456");
        _mockAuthorizationProvider.Setup(x => x.IsNonSystemUserContext()).Returns(false);

        var result = await _decorator.DisableTotpAsync(request);

        Assert.Equal(DisableTotpResultCode.UnauthorizedError, result.ResultCode);
        _mockInnerService.Verify(
            x => x.DisableTotpAsync(It.IsAny<DisableTotpRequest>()),
            Times.Never
        );
    }

    #endregion

    #region RegenerateRecoveryCodesAsync

    [Fact]
    public async Task RegenerateRecoveryCodes_DelegatesToInner_WhenHasUserContext()
    {
        var expectedResult = new RegenerateRecoveryCodesResult(
            RegenerateRecoveryCodesResultCode.Success,
            "",
            ["code1", "code2"]
        );
        _mockAuthorizationProvider.Setup(x => x.IsNonSystemUserContext()).Returns(true);
        _mockInnerService
            .Setup(x => x.RegenerateRecoveryCodesAsync(It.IsAny<RegenerateRecoveryCodesRequest>()))
            .ReturnsAsync(expectedResult);

        var result = await _decorator.RegenerateRecoveryCodesAsync(
            new RegenerateRecoveryCodesRequest()
        );

        Assert.Equal(expectedResult, result);
    }

    [Fact]
    public async Task RegenerateRecoveryCodes_ReturnsUnauthorized_WhenNoUserContext()
    {
        _mockAuthorizationProvider.Setup(x => x.IsNonSystemUserContext()).Returns(false);

        var result = await _decorator.RegenerateRecoveryCodesAsync(
            new RegenerateRecoveryCodesRequest()
        );

        Assert.Equal(RegenerateRecoveryCodesResultCode.UnauthorizedError, result.ResultCode);
        _mockInnerService.Verify(
            x => x.RegenerateRecoveryCodesAsync(It.IsAny<RegenerateRecoveryCodesRequest>()),
            Times.Never
        );
    }

    #endregion

    #region GetSecondFactorStatusAsync

    [Fact]
    public async Task GetSecondFactorStatus_DelegatesToInner_WhenHasUserContext()
    {
        var expectedResult = new SecondFactorStatusResult(
            SecondFactorStatusResultCode.Success,
            "",
            true,
            2,
            SecondFactor.Passkey,
            5,
            true
        );
        _mockAuthorizationProvider.Setup(x => x.IsNonSystemUserContext()).Returns(true);
        _mockInnerService.Setup(x => x.GetSecondFactorStatusAsync()).ReturnsAsync(expectedResult);

        var result = await _decorator.GetSecondFactorStatusAsync();

        Assert.Equal(expectedResult, result);
    }

    [Fact]
    public async Task GetSecondFactorStatus_ReturnsUnauthorized_WhenNoUserContext()
    {
        _mockAuthorizationProvider.Setup(x => x.IsNonSystemUserContext()).Returns(false);

        var result = await _decorator.GetSecondFactorStatusAsync();

        Assert.Equal(SecondFactorStatusResultCode.UnauthorizedError, result.ResultCode);
        _mockInnerService.Verify(x => x.GetSecondFactorStatusAsync(), Times.Never);
    }

    #endregion

    #region ModifyPreferredSecondFactorAsync

    [Fact]
    public async Task ModifyPreferredSecondFactor_DelegatesToInner_WhenHasUserContext()
    {
        var request = new UpdatePreferredSecondFactorRequest(SecondFactor.Totp);
        var expectedResult = new ModifyResult(ModifyResultCode.Success, "");
        _mockAuthorizationProvider.Setup(x => x.IsNonSystemUserContext()).Returns(true);
        _mockInnerService
            .Setup(x => x.ModifyPreferredSecondFactorAsync(request))
            .ReturnsAsync(expectedResult);

        var result = await _decorator.ModifyPreferredSecondFactorAsync(request);

        Assert.Equal(expectedResult, result);
    }

    [Fact]
    public async Task ModifyPreferredSecondFactor_ReturnsUnauthorized_WhenNoUserContext()
    {
        _mockAuthorizationProvider.Setup(x => x.IsNonSystemUserContext()).Returns(false);

        var result = await _decorator.ModifyPreferredSecondFactorAsync(
            new UpdatePreferredSecondFactorRequest(SecondFactor.Totp)
        );

        Assert.Equal(ModifyResultCode.UnauthorizedError, result.ResultCode);
        _mockInnerService.Verify(
            x => x.ModifyPreferredSecondFactorAsync(It.IsAny<UpdatePreferredSecondFactorRequest>()),
            Times.Never
        );
    }

    #endregion

    #region StartPasskeyReauthenticationAsync

    [Fact]
    public async Task StartPasskeyReauthentication_DelegatesToInner_WhenHasUserContext()
    {
        var expectedResult = new StartPasskeyVerificationResult(
            StartPasskeyVerificationResultCode.Success,
            "",
            "{}"
        );
        _mockAuthorizationProvider.Setup(x => x.IsNonSystemUserContext()).Returns(true);
        _mockInnerService
            .Setup(x => x.StartPasskeyReauthenticationAsync())
            .ReturnsAsync(expectedResult);

        var result = await _decorator.StartPasskeyReauthenticationAsync();

        Assert.Equal(expectedResult, result);
    }

    [Fact]
    public async Task StartPasskeyReauthentication_ReturnsUnauthorized_WhenNoUserContext()
    {
        _mockAuthorizationProvider.Setup(x => x.IsNonSystemUserContext()).Returns(false);

        var result = await _decorator.StartPasskeyReauthenticationAsync();

        Assert.Equal(StartPasskeyVerificationResultCode.UnauthorizedError, result.ResultCode);
        _mockInnerService.Verify(x => x.StartPasskeyReauthenticationAsync(), Times.Never);
    }

    #endregion

    #region Constructor Validation

    [Fact]
    public void Constructor_ThrowsOnNullInnerService() =>
        Assert.Throws<ArgumentNullException>(() =>
            new MfaServiceAuthorizationDecorator(null!, _mockAuthorizationProvider.Object)
        );

    [Fact]
    public void Constructor_ThrowsOnNullAuthorizationProvider() =>
        Assert.Throws<ArgumentNullException>(() =>
            new MfaServiceAuthorizationDecorator(_mockInnerService.Object, null!)
        );

    #endregion
}
