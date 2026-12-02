using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.OAuthAuthorizationCodes.Processors;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.UnitTests.OAuthAuthorizationCodes.Processors;

public class OAuthAuthorizationCodeProcessorAuthorizationDecoratorTests
{
    private readonly Mock<IOAuthAuthorizationCodeProcessor> _inner = new();
    private readonly Mock<IAuthorizationProvider> _authorization = new();
    private readonly OAuthAuthorizationCodeProcessorAuthorizationDecorator _decorator;

    public OAuthAuthorizationCodeProcessorAuthorizationDecoratorTests()
    {
        _decorator = new(_inner.Object, _authorization.Object);
    }

    private static IssueOAuthAuthorizationCodeRequest IssueRequest() =>
        new("app", "https://a/cb", "c", [], null);

    [Fact]
    public async Task Issue_PassesForAUserActingForThemselves()
    {
        _authorization.Setup(a => a.IsNonSystemUserContext()).Returns(true);
        _inner
            .Setup(p => p.IssueAsync(It.IsAny<IssueOAuthAuthorizationCodeRequest>()))
            .ReturnsAsync(
                new IssueOAuthAuthorizationCodeResult(
                    IssueOAuthAuthorizationCodeResultCode.Success,
                    "",
                    "code"
                )
            );

        var result = await _decorator.IssueAsync(IssueRequest());

        Assert.Equal(IssueOAuthAuthorizationCodeResultCode.Success, result.ResultCode);
    }

    [Fact]
    public async Task Issue_RefusesSystemContextAndApiKeys()
    {
        _authorization.Setup(a => a.IsNonSystemUserContext()).Returns(false);

        var result = await _decorator.IssueAsync(IssueRequest());

        Assert.Equal(IssueOAuthAuthorizationCodeResultCode.UnauthorizedError, result.ResultCode);
        _inner.Verify(
            p => p.IssueAsync(It.IsAny<IssueOAuthAuthorizationCodeRequest>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Redeem_PassesWithNoContext()
    {
        var request = new RedeemOAuthAuthorizationCodeRequest("c", "app", "https://a/cb", "v", "i");
        _inner
            .Setup(p => p.RedeemAsync(request))
            .ReturnsAsync(
                new RedeemOAuthAuthorizationCodeResult(
                    RedeemOAuthAuthorizationCodeResultCode.InvalidCodeError,
                    ""
                )
            );

        var result = await _decorator.RedeemAsync(request);

        Assert.Equal(RedeemOAuthAuthorizationCodeResultCode.InvalidCodeError, result.ResultCode);
        _authorization.Verify(a => a.IsNonSystemUserContext(), Times.Never);
    }
}
