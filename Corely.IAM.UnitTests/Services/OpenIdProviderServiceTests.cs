using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Accounts.Models;
using Corely.IAM.Models;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.OAuthAuthorizationCodes.Processors;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Processors;
using Corely.IAM.Services;
using Corely.IAM.Users.Entities;
using Corely.IAM.Users.Models;
using Corely.IAM.Users.Providers;

namespace Corely.IAM.UnitTests.Services;

public class OpenIdProviderServiceTests
{
    private readonly ServiceFactory _serviceFactory = new();
    private readonly Mock<IOAuthAuthorizationCodeProcessor> _codes = new();
    private readonly Mock<IIssuerKeyProcessor> _issuerKeys = new();
    private readonly OpenIdProviderService _service;

    public OpenIdProviderServiceTests()
    {
        _service = new(
            _codes.Object,
            _issuerKeys.Object,
            _serviceFactory.GetRequiredService<IReadonlyRepo<UserEntity>>(),
            _serviceFactory.GetRequiredService<IUserContextProvider>()
        );
    }

    [Fact]
    public async Task IssueAndRedeem_GoToTheCodeProcessor()
    {
        var issue = new IssueOAuthAuthorizationCodeRequest("app", "https://a/cb", "c", [], null);
        var redeem = new RedeemOAuthAuthorizationCodeRequest("c", "app", "https://a/cb", "v", "i");
        _codes
            .Setup(p => p.IssueAsync(issue))
            .ReturnsAsync(
                new IssueOAuthAuthorizationCodeResult(
                    IssueOAuthAuthorizationCodeResultCode.Success,
                    "",
                    "x"
                )
            );
        _codes
            .Setup(p => p.RedeemAsync(redeem))
            .ReturnsAsync(
                new RedeemOAuthAuthorizationCodeResult(
                    RedeemOAuthAuthorizationCodeResultCode.Success,
                    ""
                )
            );

        await _service.IssueOAuthAuthorizationCodeAsync(issue);
        await _service.RedeemOAuthAuthorizationCodeAsync(redeem);

        _codes.Verify(p => p.IssueAsync(issue), Times.Once);
        _codes.Verify(p => p.RedeemAsync(redeem), Times.Once);
    }

    [Fact]
    public async Task UserInfo_DescribesTheSignedInUser()
    {
        var user = await _serviceFactory
            .GetRequiredService<IRepo<UserEntity>>()
            .CreateAsync(
                new UserEntity
                {
                    Id = Guid.CreateVersion7(),
                    Username = "alice",
                    Email = "alice@example.com",
                    EmailVerifiedUtc = DateTime.UtcNow,
                }
            );
        _serviceFactory
            .GetRequiredService<IUserContextSetter>()
            .SetUserContext(
                new UserContext(
                    new User
                    {
                        Id = user.Id,
                        Username = "alice",
                        Email = "alice@example.com",
                    },
                    null,
                    "device",
                    new List<Account>()
                )
            );

        var result = await _service.GetUserInfoAsync();

        Assert.Equal(RetrieveResultCode.Success, result.ResultCode);
        Assert.Equal(new OpenIdUserInfo(user.Id, "alice", "alice@example.com", true), result.Item);
    }

    [Fact]
    public async Task UserInfo_IsNotFound_WithoutAUser()
    {
        var result = await _service.GetUserInfoAsync();

        Assert.Equal(RetrieveResultCode.NotFoundError, result.ResultCode);
        Assert.Null(result.Item);
    }

    [Fact]
    public async Task IssuerKeyMethods_GoToTheIssuerKeyProcessor()
    {
        _issuerKeys
            .Setup(p => p.GetJsonWebKeySetAsync())
            .ReturnsAsync(new AccountJsonWebKeySet([]));
        _issuerKeys
            .Setup(p => p.RotateAsync())
            .ReturnsAsync(new ModifyResult(ModifyResultCode.Success, ""));
        _issuerKeys
            .Setup(p => p.MarkCompromisedAsync(4))
            .ReturnsAsync(
                new CompromiseAccountKeyResult(CompromiseAccountKeyResultCode.Success, "")
            );

        await _service.GetIssuerJsonWebKeySetAsync();
        await _service.RotateIssuerKeyAsync();
        await _service.MarkIssuerKeyCompromisedAsync(4);

        _issuerKeys.Verify(p => p.GetJsonWebKeySetAsync(), Times.Once);
        _issuerKeys.Verify(p => p.RotateAsync(), Times.Once);
        _issuerKeys.Verify(p => p.MarkCompromisedAsync(4), Times.Once);
    }
}
