using Corely.IAM.Models;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Platform.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Services;
using Corely.IAM.UnitTests.Audits;
using Corely.IAM.Users.Models;

namespace Corely.IAM.UnitTests.Services;

public class OpenIdProviderServiceAuditDecoratorTests
{
    private readonly CapturingAuditProvider _auditProvider = new();
    private readonly Mock<IOpenIdProviderService> _inner = new();
    private readonly OpenIdProviderServiceAuditDecorator _decorator;

    public OpenIdProviderServiceAuditDecoratorTests()
    {
        _decorator = new(_inner.Object, _auditProvider);
    }

    [Fact]
    public async Task IssueCode_RecordsAnExecuteOnTheUser()
    {
        _inner
            .Setup(s =>
                s.IssueOAuthAuthorizationCodeAsync(It.IsAny<IssueOAuthAuthorizationCodeRequest>())
            )
            .ReturnsAsync(
                new IssueOAuthAuthorizationCodeResult(
                    IssueOAuthAuthorizationCodeResultCode.Success,
                    "",
                    "code"
                )
            );

        await _decorator.IssueOAuthAuthorizationCodeAsync(
            new IssueOAuthAuthorizationCodeRequest("app", "https://a/cb", "c", [], null)
        );

        var captured = Assert.Single(_auditProvider.Calls);
        Assert.Equal(AuthAction.Execute, captured.Call.Action);
        Assert.Equal(User.RESOURCE_TYPE, captured.Call.ResourceType);
        Assert.Equal(
            nameof(IssueOAuthAuthorizationCodeResultCode.Success),
            captured.Outcome!.ResultCode
        );
    }

    [Fact]
    public async Task RedeemCode_RecordsARefusal_OutsideAnyAccount()
    {
        _inner
            .Setup(s =>
                s.RedeemOAuthAuthorizationCodeAsync(It.IsAny<RedeemOAuthAuthorizationCodeRequest>())
            )
            .ReturnsAsync(
                new RedeemOAuthAuthorizationCodeResult(
                    RedeemOAuthAuthorizationCodeResultCode.InvalidCodeError,
                    ""
                )
            );

        await _decorator.RedeemOAuthAuthorizationCodeAsync(
            new RedeemOAuthAuthorizationCodeRequest("c", "app", "https://a/cb", "v", "https://i")
        );

        var captured = Assert.Single(_auditProvider.Calls);
        Assert.Equal(AuthAction.Execute, captured.Call.Action);
        Assert.Equal(Guid.Empty, captured.Call.AccountId);
        Assert.Equal(
            nameof(RedeemOAuthAuthorizationCodeResultCode.InvalidCodeError),
            captured.Outcome!.ResultCode
        );
    }

    [Fact]
    public async Task RedeemCode_ThatReplacesADevicesSession_RecordsTheRevocation_AsTheUser()
    {
        var userId = Guid.CreateVersion7();
        _inner
            .Setup(s =>
                s.RedeemOAuthAuthorizationCodeAsync(It.IsAny<RedeemOAuthAuthorizationCodeRequest>())
            )
            .ReturnsAsync(
                new RedeemOAuthAuthorizationCodeResult(
                    RedeemOAuthAuthorizationCodeResultCode.Success,
                    ""
                )
                {
                    UserId = userId,
                    ReplacedSessions = 1,
                }
            );

        await _decorator.RedeemOAuthAuthorizationCodeAsync(
            new RedeemOAuthAuthorizationCodeRequest(
                "c",
                "app",
                "https://a/cb",
                "v",
                "https://i",
                "phone-1"
            )
        );

        Assert.Equal(2, _auditProvider.Calls.Count);
        var revocation = _auditProvider.Calls[1];
        Assert.Equal(
            OpenIdProviderServiceAuditDecorator.REVOKE_REPLACED_DEVICE_SESSIONS_OPERATION,
            revocation.Operation
        );
        Assert.Equal(AuthAction.Update, revocation.Call.Action);
        Assert.Equal(User.RESOURCE_TYPE, revocation.Call.ResourceType);
        Assert.Equal(Guid.Empty, revocation.Call.AccountId);
        Assert.Equal(userId, revocation.Outcome!.ActorUserId);
    }

    [Fact]
    public async Task RedeemCode_ThatReplacesNothing_RecordsOnlyTheRedemption()
    {
        _inner
            .Setup(s =>
                s.RedeemOAuthAuthorizationCodeAsync(It.IsAny<RedeemOAuthAuthorizationCodeRequest>())
            )
            .ReturnsAsync(
                new RedeemOAuthAuthorizationCodeResult(
                    RedeemOAuthAuthorizationCodeResultCode.Success,
                    ""
                )
                {
                    UserId = Guid.CreateVersion7(),
                }
            );

        await _decorator.RedeemOAuthAuthorizationCodeAsync(
            new RedeemOAuthAuthorizationCodeRequest("c", "app", "https://a/cb", "v", "https://i")
        );

        Assert.Single(_auditProvider.Calls);
    }

    [Fact]
    public async Task UserInfo_RecordsARead()
    {
        _inner
            .Setup(s => s.GetUserInfoAsync())
            .ReturnsAsync(
                new RetrieveSingleResult<OpenIdUserInfo>(RetrieveResultCode.Success, "", null, null)
            );

        await _decorator.GetUserInfoAsync();

        Assert.Equal(AuthAction.Read, Assert.Single(_auditProvider.Calls).Call.Action);
    }

    [Fact]
    public async Task IssuerKeySet_RecordsARead_OfTheSecuritySettings()
    {
        _inner
            .Setup(s => s.GetIssuerJsonWebKeySetAsync())
            .ReturnsAsync(new AccountJsonWebKeySet([]));

        await _decorator.GetIssuerJsonWebKeySetAsync();

        var captured = Assert.Single(_auditProvider.Calls);
        Assert.Equal(AuthAction.Read, captured.Call.Action);
        Assert.Equal(SecurityPolicy.RESOURCE_TYPE, captured.Call.ResourceType);
    }

    [Fact]
    public async Task RotateIssuerKey_RecordsAnUpdate_OfTheSecuritySettings()
    {
        _inner
            .Setup(s => s.RotateIssuerKeyAsync())
            .ReturnsAsync(new ModifyResult(ModifyResultCode.Success, ""));

        await _decorator.RotateIssuerKeyAsync();

        var captured = Assert.Single(_auditProvider.Calls);
        Assert.Equal(AuthAction.Update, captured.Call.Action);
        Assert.Equal(SecurityPolicy.RESOURCE_TYPE, captured.Call.ResourceType);
    }

    [Fact]
    public async Task MarkIssuerKeyCompromised_RecordsAnUpdate_RefusalsIncluded()
    {
        _inner
            .Setup(s => s.MarkIssuerKeyCompromisedAsync(2))
            .ReturnsAsync(
                new CompromiseAccountKeyResult(CompromiseAccountKeyResultCode.UnauthorizedError, "")
            );

        await _decorator.MarkIssuerKeyCompromisedAsync(2);

        var captured = Assert.Single(_auditProvider.Calls);
        Assert.Equal(AuthAction.Update, captured.Call.Action);
        Assert.Equal(
            nameof(CompromiseAccountKeyResultCode.UnauthorizedError),
            captured.Outcome!.ResultCode
        );
    }
}
