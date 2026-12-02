using Corely.IAM.Models;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Security.Models;
using Corely.IAM.Services;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.UnitTests.Services;

public class OpenIdProviderServiceTelemetryDecoratorTests
{
    private readonly Mock<IOpenIdProviderService> _inner = new();
    private readonly Mock<ILogger<OpenIdProviderServiceTelemetryDecorator>> _logger = new();
    private readonly OpenIdProviderServiceTelemetryDecorator _decorator;

    public OpenIdProviderServiceTelemetryDecoratorTests()
    {
        _logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        _decorator = new(_inner.Object, _logger.Object);
    }

    [Fact]
    public async Task IssueCode_NeverLogsTheCode()
    {
        _inner
            .Setup(s =>
                s.IssueOAuthAuthorizationCodeAsync(It.IsAny<IssueOAuthAuthorizationCodeRequest>())
            )
            .ReturnsAsync(
                new IssueOAuthAuthorizationCodeResult(
                    IssueOAuthAuthorizationCodeResultCode.Success,
                    "",
                    "the-secret-code"
                )
            );

        await _decorator.IssueOAuthAuthorizationCodeAsync(
            new IssueOAuthAuthorizationCodeRequest("app", "https://a/cb", "c", [], null)
        );

        VerifyNeverLogged("the-secret-code");
    }

    [Fact]
    public async Task RedeemCode_NeverLogsTheCodeOrTheTokens()
    {
        _inner
            .Setup(s =>
                s.RedeemOAuthAuthorizationCodeAsync(It.IsAny<RedeemOAuthAuthorizationCodeRequest>())
            )
            .ReturnsAsync(
                new RedeemOAuthAuthorizationCodeResult(
                    RedeemOAuthAuthorizationCodeResultCode.Success,
                    "",
                    "the-access-token",
                    "the-refresh-token",
                    null,
                    "the-id-token"
                )
            );

        await _decorator.RedeemOAuthAuthorizationCodeAsync(
            new RedeemOAuthAuthorizationCodeRequest(
                "the-code",
                "app",
                "https://a/cb",
                "the-verifier",
                "i"
            )
        );

        VerifyNeverLogged("the-code");
        VerifyNeverLogged("the-verifier");
        VerifyNeverLogged("the-access-token");
        VerifyNeverLogged("the-refresh-token");
        VerifyNeverLogged("the-id-token");
    }

    [Fact]
    public async Task UserInfo_DelegatesWithoutLoggingTheUser()
    {
        _inner
            .Setup(s => s.GetUserInfoAsync())
            .ReturnsAsync(
                new RetrieveSingleResult<OpenIdUserInfo>(
                    RetrieveResultCode.Success,
                    "",
                    new OpenIdUserInfo(Guid.CreateVersion7(), "alice", "alice@example.com", true),
                    null
                )
            );

        var result = await _decorator.GetUserInfoAsync();

        Assert.Equal(RetrieveResultCode.Success, result.ResultCode);
        VerifyNeverLogged("alice@example.com");
    }

    [Fact]
    public async Task IssuerKeyAndRotation_Delegate()
    {
        _inner
            .Setup(s => s.GetIssuerJsonWebKeySetAsync())
            .ReturnsAsync(new AccountJsonWebKeySet([]));
        _inner
            .Setup(s => s.RotateIssuerKeyAsync())
            .ReturnsAsync(new ModifyResult(ModifyResultCode.Success, ""));
        _inner
            .Setup(s => s.MarkIssuerKeyCompromisedAsync(3))
            .ReturnsAsync(
                new CompromiseAccountKeyResult(CompromiseAccountKeyResultCode.Success, "")
            );

        await _decorator.GetIssuerJsonWebKeySetAsync();
        await _decorator.RotateIssuerKeyAsync();
        await _decorator.MarkIssuerKeyCompromisedAsync(3);

        _inner.Verify(s => s.GetIssuerJsonWebKeySetAsync(), Times.Once);
        _inner.Verify(s => s.RotateIssuerKeyAsync(), Times.Once);
        _inner.Verify(s => s.MarkIssuerKeyCompromisedAsync(3), Times.Once);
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
