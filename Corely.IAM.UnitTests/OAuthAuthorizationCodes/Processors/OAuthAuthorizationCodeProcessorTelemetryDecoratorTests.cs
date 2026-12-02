using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.OAuthAuthorizationCodes.Processors;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.UnitTests.OAuthAuthorizationCodes.Processors;

public class OAuthAuthorizationCodeProcessorTelemetryDecoratorTests
{
    private readonly Mock<IOAuthAuthorizationCodeProcessor> _inner = new();
    private readonly Mock<ILogger<OAuthAuthorizationCodeProcessorTelemetryDecorator>> _logger =
        new();
    private readonly OAuthAuthorizationCodeProcessorTelemetryDecorator _decorator;

    public OAuthAuthorizationCodeProcessorTelemetryDecoratorTests()
    {
        _logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        _decorator = new(_inner.Object, _logger.Object);
    }

    [Fact]
    public async Task Issue_DelegatesWithoutLoggingTheCode()
    {
        _inner
            .Setup(p => p.IssueAsync(It.IsAny<IssueOAuthAuthorizationCodeRequest>()))
            .ReturnsAsync(
                new IssueOAuthAuthorizationCodeResult(
                    IssueOAuthAuthorizationCodeResultCode.Success,
                    "",
                    "the-secret-code"
                )
            );

        var result = await _decorator.IssueAsync(
            new IssueOAuthAuthorizationCodeRequest("app", "https://a/cb", "c", [], null)
        );

        Assert.Equal("the-secret-code", result.Code);
        VerifyNeverLogged("the-secret-code");
    }

    [Fact]
    public async Task Redeem_DelegatesWithoutLoggingTheCodeOrTokens()
    {
        _inner
            .Setup(p => p.RedeemAsync(It.IsAny<RedeemOAuthAuthorizationCodeRequest>()))
            .ReturnsAsync(
                new RedeemOAuthAuthorizationCodeResult(
                    RedeemOAuthAuthorizationCodeResultCode.Success,
                    "",
                    "the-access-token",
                    "the-refresh-token"
                )
            );

        await _decorator.RedeemAsync(
            new RedeemOAuthAuthorizationCodeRequest("the-code", "app", "https://a/cb", "v", "i")
        );

        VerifyNeverLogged("the-code");
        VerifyNeverLogged("the-access-token");
        VerifyNeverLogged("the-refresh-token");
    }

    private void VerifyNeverLogged(string secret) =>
        _logger.Verify(
            l =>
                l.Log(
                    It.IsAny<LogLevel>(),
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains(secret)),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()
                ),
            Times.Never
        );
}
