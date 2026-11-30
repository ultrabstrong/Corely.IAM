using Corely.IAM.RecoveryCodes.Processors;
using Corely.IAM.Security.Providers;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.UnitTests.RecoveryCodes.Processors;

public class RecoveryCodeProcessorDecoratorTests
{
    private readonly Mock<IRecoveryCodeProcessor> _mockInnerProcessor = new();
    private readonly Mock<IAuthorizationProvider> _mockAuthorizationProvider = new();
    private readonly Mock<ILogger<RecoveryCodeProcessorTelemetryDecorator>> _mockLogger = new();
    private readonly Guid _userId = Guid.CreateVersion7();

    private RecoveryCodeProcessorAuthorizationDecorator Authorization() =>
        new(_mockInnerProcessor.Object, _mockAuthorizationProvider.Object);

    private void Authorize(bool authorized) =>
        _mockAuthorizationProvider
            .Setup(x => x.IsAuthorizedForOwnUser(_userId, It.IsAny<bool>()))
            .Returns(authorized);

    [Fact]
    public async Task Authorization_LetsTheOwnUserIssueCountAndDelete()
    {
        Authorize(true);
        _mockInnerProcessor.Setup(x => x.IssueRecoveryCodesAsync(_userId)).ReturnsAsync(["A"]);
        _mockInnerProcessor.Setup(x => x.CountRemainingRecoveryCodesAsync(_userId)).ReturnsAsync(4);
        var decorator = Authorization();

        Assert.Equal(["A"], await decorator.IssueRecoveryCodesAsync(_userId));
        Assert.Equal(4, await decorator.CountRemainingRecoveryCodesAsync(_userId));
        await decorator.DeleteRecoveryCodesAsync(_userId);

        _mockInnerProcessor.Verify(x => x.DeleteRecoveryCodesAsync(_userId), Times.Once);
    }

    [Fact]
    public async Task Authorization_RefusesAnotherUser()
    {
        Authorize(false);
        var decorator = Authorization();

        Assert.Empty(await decorator.IssueRecoveryCodesAsync(_userId));
        Assert.Equal(0, await decorator.CountRemainingRecoveryCodesAsync(_userId));
        await decorator.DeleteRecoveryCodesAsync(_userId);

        _mockInnerProcessor.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Authorization_LetsVerificationThrough_ForSignIn()
    {
        _mockInnerProcessor
            .Setup(x => x.VerifyRecoveryCodeAsync(_userId, "code"))
            .ReturnsAsync(true);

        Assert.True(await Authorization().VerifyRecoveryCodeAsync(_userId, "code"));
        _mockAuthorizationProvider.Verify(
            x => x.IsAuthorizedForOwnUser(It.IsAny<Guid>(), It.IsAny<bool>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Telemetry_DelegatesEveryMethod_WithoutLoggingIssuedCodes()
    {
        _mockLogger.Setup(x => x.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        _mockInnerProcessor.Setup(x => x.IssueRecoveryCodesAsync(_userId)).ReturnsAsync(["SECRET"]);
        var decorator = new RecoveryCodeProcessorTelemetryDecorator(
            _mockInnerProcessor.Object,
            _mockLogger.Object
        );

        Assert.Equal(["SECRET"], await decorator.IssueRecoveryCodesAsync(_userId));
        await decorator.VerifyRecoveryCodeAsync(_userId, "code");
        await decorator.CountRemainingRecoveryCodesAsync(_userId);
        await decorator.DeleteRecoveryCodesAsync(_userId);

        _mockInnerProcessor.Verify(x => x.VerifyRecoveryCodeAsync(_userId, "code"), Times.Once);
        _mockInnerProcessor.Verify(x => x.CountRemainingRecoveryCodesAsync(_userId), Times.Once);
        _mockInnerProcessor.Verify(x => x.DeleteRecoveryCodesAsync(_userId), Times.Once);
        _mockLogger.Verify(
            x =>
                x.Log(
                    It.IsAny<LogLevel>(),
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("SECRET")),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()
                ),
            Times.Never
        );
    }
}
