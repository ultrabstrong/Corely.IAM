using Corely.IAM.Audits.Providers;
using Corely.IAM.Models;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Platform.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Services;

namespace Corely.IAM.UnitTests.Services;

public class OpenIdProviderServiceAuthorizationDecoratorTests
{
    private readonly Mock<IOpenIdProviderService> _inner = new();
    private readonly Mock<IAuthorizationProvider> _authorization = new();
    private readonly Mock<IAuditAccessProvider> _auditAccess = new();
    private readonly OpenIdProviderServiceAuthorizationDecorator _decorator;

    public OpenIdProviderServiceAuthorizationDecoratorTests()
    {
        _decorator = new(_inner.Object, _authorization.Object, _auditAccess.Object);
    }

    private static IssueOAuthAuthorizationCodeRequest IssueRequest() =>
        new("app", "https://a/cb", "c", [], null);

    [Fact]
    public async Task IssueCode_PassesForASignedInUser()
    {
        _authorization.Setup(a => a.IsNonSystemUserContext()).Returns(true);
        var expected = new IssueOAuthAuthorizationCodeResult(
            IssueOAuthAuthorizationCodeResultCode.Success,
            "",
            "code"
        );
        _inner
            .Setup(s =>
                s.IssueOAuthAuthorizationCodeAsync(It.IsAny<IssueOAuthAuthorizationCodeRequest>())
            )
            .ReturnsAsync(expected);

        Assert.Equal(expected, await _decorator.IssueOAuthAuthorizationCodeAsync(IssueRequest()));
    }

    [Fact]
    public async Task IssueCode_RefusesSystemContextAndApiKeys()
    {
        _authorization.Setup(a => a.IsNonSystemUserContext()).Returns(false);

        var result = await _decorator.IssueOAuthAuthorizationCodeAsync(IssueRequest());

        Assert.Equal(IssueOAuthAuthorizationCodeResultCode.UnauthorizedError, result.ResultCode);
        _inner.Verify(
            s => s.IssueOAuthAuthorizationCodeAsync(It.IsAny<IssueOAuthAuthorizationCodeRequest>()),
            Times.Never
        );
    }

    [Fact]
    public async Task RedeemCode_PassesWithNoContext()
    {
        var request = new RedeemOAuthAuthorizationCodeRequest("c", "app", "https://a/cb", "v", "i");
        var expected = new RedeemOAuthAuthorizationCodeResult(
            RedeemOAuthAuthorizationCodeResultCode.Success,
            ""
        );
        _inner.Setup(s => s.RedeemOAuthAuthorizationCodeAsync(request)).ReturnsAsync(expected);

        Assert.Equal(expected, await _decorator.RedeemOAuthAuthorizationCodeAsync(request));
    }

    [Fact]
    public async Task UserInfo_RefusesWithoutAUser()
    {
        _authorization.Setup(a => a.IsNonSystemUserContext()).Returns(false);

        var result = await _decorator.GetUserInfoAsync();

        Assert.Equal(RetrieveResultCode.UnauthorizedError, result.ResultCode);
        _inner.Verify(s => s.GetUserInfoAsync(), Times.Never);
    }

    [Fact]
    public async Task IssuerKeySet_PassesWithNoContext()
    {
        var expected = new AccountJsonWebKeySet([]);
        _inner.Setup(s => s.GetIssuerJsonWebKeySetAsync()).ReturnsAsync(expected);

        Assert.Same(expected, await _decorator.GetIssuerJsonWebKeySetAsync());
    }

    [Fact]
    public async Task RotateIssuerKey_NeedsUpdateOnThePlatformSecuritySettings()
    {
        _auditAccess
            .Setup(a =>
                a.HoldsInPlatformAccountAsync(AuthAction.Update, SecurityPolicy.RESOURCE_TYPE)
            )
            .ReturnsAsync(false);

        var result = await _decorator.RotateIssuerKeyAsync();

        Assert.Equal(ModifyResultCode.UnauthorizedError, result.ResultCode);
        _inner.Verify(s => s.RotateIssuerKeyAsync(), Times.Never);
    }

    [Fact]
    public async Task RotateIssuerKey_PassesForAPlatformMemberWithUpdate()
    {
        _auditAccess
            .Setup(a =>
                a.HoldsInPlatformAccountAsync(AuthAction.Update, SecurityPolicy.RESOURCE_TYPE)
            )
            .ReturnsAsync(true);
        _inner
            .Setup(s => s.RotateIssuerKeyAsync())
            .ReturnsAsync(new ModifyResult(ModifyResultCode.Success, ""));

        var result = await _decorator.RotateIssuerKeyAsync();

        Assert.Equal(ModifyResultCode.Success, result.ResultCode);
    }

    [Fact]
    public async Task MarkIssuerKeyCompromised_NeedsUpdateOnThePlatformSecuritySettings()
    {
        _auditAccess
            .Setup(a =>
                a.HoldsInPlatformAccountAsync(AuthAction.Update, SecurityPolicy.RESOURCE_TYPE)
            )
            .ReturnsAsync(false);

        var result = await _decorator.MarkIssuerKeyCompromisedAsync(1);

        Assert.Equal(CompromiseAccountKeyResultCode.UnauthorizedError, result.ResultCode);
        _inner.Verify(s => s.MarkIssuerKeyCompromisedAsync(It.IsAny<int>()), Times.Never);
    }
}
