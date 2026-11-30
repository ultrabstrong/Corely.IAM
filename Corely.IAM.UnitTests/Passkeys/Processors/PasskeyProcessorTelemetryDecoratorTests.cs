using Corely.IAM.Models;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Passkeys.Processors;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.UnitTests.Passkeys.Processors;

public class PasskeyProcessorTelemetryDecoratorTests
{
    private readonly Mock<IPasskeyProcessor> _mockInnerProcessor = new();
    private readonly Mock<ILogger<PasskeyProcessorTelemetryDecorator>> _mockLogger = new();
    private readonly PasskeyProcessorTelemetryDecorator _decorator;
    private readonly Guid _userId = Guid.CreateVersion7();

    public PasskeyProcessorTelemetryDecoratorTests()
    {
        _mockLogger.Setup(x => x.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        _decorator = new PasskeyProcessorTelemetryDecorator(
            _mockInnerProcessor.Object,
            _mockLogger.Object
        );
    }

    [Fact]
    public async Task StartRegistration_DelegatesWithoutLoggingTheOptions()
    {
        var expected = new StartPasskeyRegistrationResult(
            StartPasskeyRegistrationResultCode.Success,
            string.Empty,
            "{}"
        );
        _mockInnerProcessor
            .Setup(x => x.StartPasskeyRegistrationAsync(_userId))
            .ReturnsAsync(expected);

        Assert.Equal(expected, await _decorator.StartPasskeyRegistrationAsync(_userId));
        VerifyLoggedWithResult(Times.Never());
    }

    [Fact]
    public async Task StartVerification_DelegatesWithoutLoggingTheOptions()
    {
        var expected = new StartPasskeyVerificationResult(
            StartPasskeyVerificationResultCode.Success,
            string.Empty,
            "{}"
        );
        _mockInnerProcessor
            .Setup(x =>
                x.StartPasskeyVerificationAsync(
                    _userId,
                    PasskeyChallengePurpose.Reauthenticate,
                    null
                )
            )
            .ReturnsAsync(expected);

        Assert.Equal(
            expected,
            await _decorator.StartPasskeyVerificationAsync(
                _userId,
                PasskeyChallengePurpose.Reauthenticate,
                null
            )
        );
        VerifyLoggedWithResult(Times.Never());
    }

    [Fact]
    public async Task Verify_DelegatesAndLogsTheOutcome()
    {
        var assertion = new PasskeyAssertion("id", "data", "client", "signature", null);
        _mockInnerProcessor
            .Setup(x =>
                x.VerifyPasskeyAsync(
                    _userId,
                    assertion,
                    PasskeyChallengePurpose.Reauthenticate,
                    null
                )
            )
            .ReturnsAsync(true);

        Assert.True(
            await _decorator.VerifyPasskeyAsync(
                _userId,
                assertion,
                PasskeyChallengePurpose.Reauthenticate,
                null
            )
        );
        VerifyLoggedWithResult();
    }

    [Fact]
    public async Task Register_DelegatesAndLogsTheOutcome()
    {
        var request = new RegisterPasskeyRequest(Name: "Laptop", Attestation: null!);
        var expected = new RegisterPasskeyResult(
            RegisterPasskeyResultCode.Success,
            string.Empty,
            Guid.CreateVersion7(),
            null
        );
        _mockInnerProcessor
            .Setup(x => x.RegisterPasskeyAsync(_userId, request))
            .ReturnsAsync(expected);

        Assert.Equal(expected, await _decorator.RegisterPasskeyAsync(_userId, request));
        VerifyLoggedWithResult();
    }

    [Fact]
    public async Task OtherMethods_Delegate()
    {
        var update = new UpdatePasskeyRequest(Guid.CreateVersion7(), "Phone");
        var passkeyId = Guid.CreateVersion7();
        _mockInnerProcessor.Setup(x => x.CountPasskeysAsync(_userId)).ReturnsAsync(2);
        _mockInnerProcessor.Setup(x => x.CountPasskeyOnlyUsersAsync()).ReturnsAsync(3);

        await _decorator.ListPasskeysAsync(_userId);
        await _decorator.ModifyPasskeyAsync(_userId, update);
        await _decorator.DeregisterPasskeyAsync(_userId, passkeyId);

        Assert.Equal(2, await _decorator.CountPasskeysAsync(_userId));
        Assert.Equal(3, await _decorator.CountPasskeyOnlyUsersAsync());
        _mockInnerProcessor.Verify(x => x.ListPasskeysAsync(_userId), Times.Once);
        _mockInnerProcessor.Verify(x => x.ModifyPasskeyAsync(_userId, update), Times.Once);
        _mockInnerProcessor.Verify(x => x.DeregisterPasskeyAsync(_userId, passkeyId), Times.Once);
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
