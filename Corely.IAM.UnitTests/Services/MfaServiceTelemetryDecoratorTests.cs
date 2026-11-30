using Corely.IAM.Models;
using Corely.IAM.RecoveryCodes.Models;
using Corely.IAM.Services;
using Corely.IAM.TotpAuths.Models;
using Corely.IAM.Users.Enums;
using Corely.IAM.Users.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.UnitTests.Services;

public class MfaServiceTelemetryDecoratorTests
{
    private readonly Mock<IMfaService> _mockInnerService = new();
    private readonly Mock<ILogger<MfaServiceTelemetryDecorator>> _mockLogger = new();
    private readonly MfaServiceTelemetryDecorator _decorator;

    public MfaServiceTelemetryDecoratorTests()
    {
        _decorator = new MfaServiceTelemetryDecorator(_mockInnerService.Object, _mockLogger.Object);
    }

    [Fact]
    public void Constructor_ThrowsOnNullInnerService() =>
        Assert.Throws<ArgumentNullException>(() =>
            new MfaServiceTelemetryDecorator(null!, _mockLogger.Object)
        );

    [Fact]
    public void Constructor_ThrowsOnNullLogger() =>
        Assert.Throws<ArgumentNullException>(() =>
            new MfaServiceTelemetryDecorator(_mockInnerService.Object, null!)
        );

    [Fact]
    public async Task EnableTotp_DelegatesToInner_WithoutLoggingTheSecret()
    {
        var expectedResult = new EnableTotpResult(
            EnableTotpResultCode.Success,
            string.Empty,
            "secret",
            "otpauth://uri",
            ["code1", "code2"]
        );
        _mockInnerService
            .Setup(x => x.EnableTotpAsync(It.IsAny<EnableTotpRequest>()))
            .ReturnsAsync(expectedResult);

        var result = await _decorator.EnableTotpAsync(new EnableTotpRequest());

        Assert.Equal(expectedResult, result);
        _mockInnerService.Verify(x => x.EnableTotpAsync(It.IsAny<EnableTotpRequest>()), Times.Once);
        VerifyLoggedWithResult(Times.Never());
    }

    [Fact]
    public async Task ConfirmTotp_DelegatesToInnerAndLogsResult()
    {
        var request = new ConfirmTotpRequest("123456");
        var expectedResult = new ConfirmTotpResult(ConfirmTotpResultCode.Success, string.Empty);
        _mockInnerService.Setup(x => x.ConfirmTotpAsync(request)).ReturnsAsync(expectedResult);

        var result = await _decorator.ConfirmTotpAsync(request);

        Assert.Equal(expectedResult, result);
        _mockInnerService.Verify(x => x.ConfirmTotpAsync(request), Times.Once);
        VerifyLoggedWithResult();
    }

    [Fact]
    public async Task ConfirmTotp_LogsFailureResult()
    {
        var request = new ConfirmTotpRequest("000000");
        var expectedResult = new ConfirmTotpResult(
            ConfirmTotpResultCode.InvalidCodeError,
            "invalid"
        );
        _mockInnerService.Setup(x => x.ConfirmTotpAsync(request)).ReturnsAsync(expectedResult);

        var result = await _decorator.ConfirmTotpAsync(request);

        Assert.Equal(expectedResult, result);
        VerifyLoggedWithResult();
    }

    [Fact]
    public async Task DisableTotp_DelegatesToInnerAndLogsResult()
    {
        var request = new DisableTotpRequest("123456");
        var expectedResult = new DisableTotpResult(DisableTotpResultCode.Success, string.Empty);
        _mockInnerService.Setup(x => x.DisableTotpAsync(request)).ReturnsAsync(expectedResult);

        var result = await _decorator.DisableTotpAsync(request);

        Assert.Equal(expectedResult, result);
        _mockInnerService.Verify(x => x.DisableTotpAsync(request), Times.Once);
        VerifyLoggedWithResult();
    }

    [Fact]
    public async Task RegenerateRecoveryCodes_DelegatesToInner_WithoutLoggingTheCodes()
    {
        var expectedResult = new RegenerateRecoveryCodesResult(
            RegenerateRecoveryCodesResultCode.Success,
            string.Empty,
            ["code1", "code2"]
        );
        _mockInnerService
            .Setup(x => x.RegenerateRecoveryCodesAsync(It.IsAny<RegenerateRecoveryCodesRequest>()))
            .ReturnsAsync(expectedResult);

        var result = await _decorator.RegenerateRecoveryCodesAsync(
            new RegenerateRecoveryCodesRequest()
        );

        Assert.Equal(expectedResult, result);
        VerifyLoggedWithResult(Times.Never());
    }

    [Fact]
    public async Task GetSecondFactorStatus_DelegatesToInnerAndLogsResult()
    {
        var expectedResult = new SecondFactorStatusResult(
            SecondFactorStatusResultCode.Success,
            string.Empty,
            true,
            1,
            null,
            5,
            true
        );
        _mockInnerService.Setup(x => x.GetSecondFactorStatusAsync()).ReturnsAsync(expectedResult);

        var result = await _decorator.GetSecondFactorStatusAsync();

        Assert.Equal(expectedResult, result);
        VerifyLoggedWithResult();
    }

    [Fact]
    public async Task ModifyPreferredSecondFactor_DelegatesToInnerAndLogsResult()
    {
        var request = new UpdatePreferredSecondFactorRequest(SecondFactor.Passkey);
        var expectedResult = new ModifyResult(ModifyResultCode.Success, string.Empty);
        _mockInnerService
            .Setup(x => x.ModifyPreferredSecondFactorAsync(request))
            .ReturnsAsync(expectedResult);

        var result = await _decorator.ModifyPreferredSecondFactorAsync(request);

        Assert.Equal(expectedResult, result);
        VerifyLoggedWithResult();
    }

    [Fact]
    public async Task StartPasskeyReauthentication_DelegatesToInner_WithoutLoggingTheOptions()
    {
        var expectedResult = new StartPasskeyVerificationResult(
            StartPasskeyVerificationResultCode.Success,
            string.Empty,
            "{}"
        );
        _mockInnerService
            .Setup(x => x.StartPasskeyReauthenticationAsync())
            .ReturnsAsync(expectedResult);

        var result = await _decorator.StartPasskeyReauthenticationAsync();

        Assert.Equal(expectedResult, result);
        VerifyLoggedWithResult(Times.Never());
    }

    [Fact]
    public async Task EnableTotp_DoesNotSwallowExceptions()
    {
        _mockInnerService
            .Setup(x => x.EnableTotpAsync(It.IsAny<EnableTotpRequest>()))
            .ThrowsAsync(new InvalidOperationException("boom"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _decorator.EnableTotpAsync(new EnableTotpRequest())
        );
    }

    private void VerifyLoggedWithResult(Times? times = null) =>
        _mockLogger.Verify(
            x =>
                x.Log(
                    LogLevel.Trace,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("with result")),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()
                ),
            times ?? Times.Once()
        );
}
