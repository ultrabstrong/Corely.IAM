using Corely.IAM.Accounts.Models;
using Corely.IAM.Accounts.Processors;
using Corely.IAM.ApiKeys.Processors;
using Corely.IAM.Audits.Models;
using Corely.IAM.Audits.Providers;
using Corely.IAM.BasicAuths.Models;
using Corely.IAM.BasicAuths.Processors;
using Corely.IAM.Groups.Models;
using Corely.IAM.Groups.Processors;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Processors;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Permissions.Processors;
using Corely.IAM.Roles.Models;
using Corely.IAM.Roles.Processors;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Services;
using Corely.IAM.Users.Models;
using Corely.IAM.Users.Processors;
using Corely.IAM.Users.Providers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Corely.IAM.UnitTests.Services;

public class DeregistrationServiceTests
{
    private readonly Mock<ISecondFactorProvider> _mockSecondFactorProvider = new();
    private readonly Mock<IPasskeyProcessor> _mockPasskeyProcessor = new();
    private readonly Mock<IAuthenticationProvider> _mockAuthenticationProvider = new();
    private const string TEST_DEVICE_ID = "test-device";

    private readonly Mock<ILogger<DeregistrationService>> _mockLogger = new();
    private readonly Mock<IPermissionProcessor> _mockPermissionProcessor = new();
    private readonly Mock<IRoleProcessor> _mockRoleProcessor = new();
    private readonly Mock<IGroupProcessor> _mockGroupProcessor = new();
    private readonly Mock<IAccountProcessor> _mockAccountProcessor = new();
    private readonly Mock<IAccountClosureProcessor> _mockAccountClosureProcessor = new();
    private readonly Mock<IUserProcessor> _mockUserProcessor = new();
    private readonly Mock<IBasicAuthProcessor> _mockBasicAuthProcessor = new();
    private readonly Mock<IUserContextProvider> _mockUserContextProvider = new();
    private readonly Mock<IUserContextSetter> _mockUserContextSetter = new();
    private readonly Mock<IAuthorizationCacheClearer> _mockAuthorizationCacheClearer = new();
    private readonly Mock<IReauthenticationProvider> _mockReauthenticationProvider = new();
    private readonly AuditSettingsCache _auditSettingsCache = new(
        TimeProvider.System,
        Options.Create(new AuditOptions())
    );
    private readonly DeregistrationService _service;
    private readonly UserContext _userContext;

    public DeregistrationServiceTests()
    {
        var currentAccountId = Guid.CreateVersion7();
        _userContext = new UserContext(
            new User() { Id = Guid.CreateVersion7() },
            new Account() { Id = currentAccountId },
            TEST_DEVICE_ID,
            [new Account() { Id = Guid.CreateVersion7() }, new Account() { Id = currentAccountId }]
        );

        _mockUserContextProvider.Setup(x => x.GetUserContext()).Returns(() => _userContext);

        _service = new DeregistrationService(
            _mockLogger.Object,
            _mockPermissionProcessor.Object,
            _mockRoleProcessor.Object,
            _mockGroupProcessor.Object,
            _mockAccountProcessor.Object,
            _mockUserProcessor.Object,
            _mockBasicAuthProcessor.Object,
            new Mock<IApiKeyProcessor>().Object,
            _mockUserContextProvider.Object,
            _mockUserContextSetter.Object,
            _mockAuthorizationCacheClearer.Object,
            _mockReauthenticationProvider.Object,
            _auditSettingsCache,
            _mockAuthenticationProvider.Object,
            _mockAccountClosureProcessor.Object,
            _mockPasskeyProcessor.Object,
            _mockSecondFactorProvider.Object
        );

        _mockAccountClosureProcessor
            .Setup(x => x.PurgeAccountDataAsync(It.IsAny<Guid>()))
            .ReturnsAsync(new CloseAccountResult(CloseAccountResultCode.Success, string.Empty));

        _mockReauthenticationProvider
            .Setup(x => x.VerifyCurrentPasswordAsync(It.IsAny<Guid>(), It.IsAny<string?>()))
            .ReturnsAsync(ReauthenticationResult.Succeeded);
        _mockReauthenticationProvider
            .Setup(x => x.VerifySecondFactorAsync(It.IsAny<Guid>(), It.IsAny<SecondFactorProof>()))
            .ReturnsAsync(ReauthenticationResult.Succeeded);
    }

    #region DeregisterBasicAuthAsync Tests

    [Theory]
    [InlineData(DeleteBasicAuthResultCode.Success, DeregisterBasicAuthResultCode.Success)]
    [InlineData(
        DeleteBasicAuthResultCode.NotFoundError,
        DeregisterBasicAuthResultCode.NotFoundError
    )]
    [InlineData(
        DeleteBasicAuthResultCode.LastAuthMethodError,
        DeregisterBasicAuthResultCode.LastAuthMethodError
    )]
    public async Task DeregisterBasicAuth_ReturnsTheDeleteResult_WhenChecksPass(
        Enum deleteResultCode,
        DeregisterBasicAuthResultCode expected
    )
    {
        _mockBasicAuthProcessor
            .Setup(x => x.DeleteBasicAuthAsync(It.IsAny<Guid>()))
            .ReturnsAsync(
                new DeleteBasicAuthResult((DeleteBasicAuthResultCode)deleteResultCode, "delete")
            );

        var result = await _service.DeregisterBasicAuthAsync(new("current", "123456"));

        Assert.Equal(expected, result.ResultCode);
        var userId = _userContext.User!.Id;
        _mockReauthenticationProvider.Verify(
            x => x.VerifyCurrentPasswordAsync(userId, "current"),
            Times.Once
        );
        _mockReauthenticationProvider.Verify(
            x =>
                x.VerifySecondFactorAsync(
                    userId,
                    It.Is<SecondFactorProof>(p => p.Code == "123456")
                ),
            Times.Once
        );
        _mockBasicAuthProcessor.Verify(x => x.DeleteBasicAuthAsync(userId), Times.Once);
        _mockAuthenticationProvider.Verify(
            x => x.RevokeAllUserAuthTokensAsync(userId, It.IsAny<Guid?>()),
            expected == DeregisterBasicAuthResultCode.Success ? Times.Once() : Times.Never()
        );
    }

    [Theory]
    [InlineData(
        nameof(ReauthenticationResultCode.BasicAuthNotFoundError),
        DeregisterBasicAuthResultCode.NotFoundError
    )]
    [InlineData(
        nameof(ReauthenticationResultCode.InvalidCurrentPasswordError),
        DeregisterBasicAuthResultCode.InvalidCurrentPasswordError
    )]
    [InlineData(
        nameof(ReauthenticationResultCode.UserLockedError),
        DeregisterBasicAuthResultCode.UserLockedError
    )]
    public async Task DeregisterBasicAuth_DoesNotDelete_WhenCurrentPasswordCheckFails(
        string passwordResultCode,
        DeregisterBasicAuthResultCode expected
    )
    {
        _mockReauthenticationProvider
            .Setup(x => x.VerifyCurrentPasswordAsync(It.IsAny<Guid>(), It.IsAny<string?>()))
            .ReturnsAsync(
                new ReauthenticationResult(
                    Enum.Parse<ReauthenticationResultCode>(passwordResultCode),
                    "no"
                )
            );

        var result = await _service.DeregisterBasicAuthAsync(new("wrong"));

        Assert.Equal(expected, result.ResultCode);
        _mockReauthenticationProvider.Verify(
            x => x.VerifySecondFactorAsync(It.IsAny<Guid>(), It.IsAny<SecondFactorProof>()),
            Times.Never
        );
        _mockBasicAuthProcessor.Verify(x => x.DeleteBasicAuthAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Theory]
    [InlineData(DeregisterBasicAuthResultCode.SecondFactorRequiredError)]
    [InlineData(DeregisterBasicAuthResultCode.InvalidSecondFactorError)]
    public async Task DeregisterBasicAuth_DoesNotDelete_WhenTotpCheckFails(
        DeregisterBasicAuthResultCode expected
    )
    {
        _mockReauthenticationProvider
            .Setup(x => x.VerifySecondFactorAsync(It.IsAny<Guid>(), It.IsAny<SecondFactorProof>()))
            .ReturnsAsync(
                new ReauthenticationResult(
                    Enum.Parse<ReauthenticationResultCode>(expected.ToString()),
                    "no"
                )
            );

        var result = await _service.DeregisterBasicAuthAsync(new("current"));

        Assert.Equal(expected, result.ResultCode);
        _mockBasicAuthProcessor.Verify(x => x.DeleteBasicAuthAsync(It.IsAny<Guid>()), Times.Never);
    }

    #endregion

    #region DeregisterUserAsync Tests

    [Fact]
    public async Task DeregisterUser_ReturnsSuccess_WhenProcessorSucceeds()
    {
        var processorResult = new DeleteUserResult(DeleteUserResultCode.Success, string.Empty);
        _mockUserProcessor
            .Setup(x => x.DeleteUserAsync(It.IsAny<Guid>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterUserAsync();

        Assert.Equal(DeregisterUserResultCode.Success, result.ResultCode);
        _mockUserProcessor.Verify(x => x.DeleteUserAsync(_userContext.User!.Id), Times.Once);
        _mockUserContextSetter.Verify(x => x.ClearUserContext(_userContext.User!.Id), Times.Once);
        _mockAuthorizationCacheClearer.Verify(x => x.ClearCache(), Times.Once);
    }

    [Fact]
    public async Task DeregisterUser_ReturnsUserNotFound_WhenUserDoesNotExist()
    {
        var processorResult = new DeleteUserResult(
            DeleteUserResultCode.UserNotFoundError,
            "User not found"
        );
        _mockUserProcessor
            .Setup(x => x.DeleteUserAsync(It.IsAny<Guid>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterUserAsync();

        Assert.Equal(DeregisterUserResultCode.UserNotFoundError, result.ResultCode);
        _mockUserContextSetter.Verify(x => x.ClearUserContext(It.IsAny<Guid>()), Times.Never);
        _mockAuthorizationCacheClearer.Verify(x => x.ClearCache(), Times.Never);
    }

    [Fact]
    public async Task DeregisterUser_ReturnsUserIsSoleAccountOwnerError_WhenUserIsSoleOwner()
    {
        var processorResult = new DeleteUserResult(
            DeleteUserResultCode.UserIsSoleAccountOwnerError,
            "User is sole account owner"
        );
        _mockUserProcessor
            .Setup(x => x.DeleteUserAsync(It.IsAny<Guid>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterUserAsync();

        Assert.Equal(DeregisterUserResultCode.UserIsSoleAccountOwnerError, result.ResultCode);
        _mockUserContextSetter.Verify(x => x.ClearUserContext(It.IsAny<Guid>()), Times.Never);
        _mockAuthorizationCacheClearer.Verify(x => x.ClearCache(), Times.Never);
    }

    [Fact]
    public async Task DeregisterUser_ReturnsUnauthorizedError_WhenUnauthorized()
    {
        var processorResult = new DeleteUserResult(
            DeleteUserResultCode.UnauthorizedError,
            "Unauthorized"
        );
        _mockUserProcessor
            .Setup(x => x.DeleteUserAsync(It.IsAny<Guid>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterUserAsync();

        Assert.Equal(DeregisterUserResultCode.UnauthorizedError, result.ResultCode);
        _mockUserContextSetter.Verify(x => x.ClearUserContext(It.IsAny<Guid>()), Times.Never);
        _mockAuthorizationCacheClearer.Verify(x => x.ClearCache(), Times.Never);
    }

    #endregion

    #region DeregisterAccountAsync Tests

    [Fact]
    public async Task DeregisterAccount_ReturnsSuccess_WhenProcessorSucceeds()
    {
        var processorResult = new DeleteAccountResult(
            DeleteAccountResultCode.Success,
            string.Empty
        );
        _mockAccountProcessor
            .Setup(x => x.DeleteAccountAsync(It.IsAny<Guid>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterAccountAsync(
            new DeregisterAccountRequest(_userContext.CurrentAccount!.Id)
        );

        Assert.Equal(DeregisterAccountResultCode.Success, result.ResultCode);
        _mockAccountProcessor.Verify(
            x => x.DeleteAccountAsync(_userContext.CurrentAccount!.Id),
            Times.Once
        );
    }

    [Theory]
    [InlineData(DeleteAccountResultCode.Success, false)]
    [InlineData(DeleteAccountResultCode.AccountNotFoundError, true)]
    public async Task DeregisterAccount_ClearsCachedAuditSettings_OnlyWhenDeleted(
        Enum deleteResultCode,
        bool stillCached
    )
    {
        var accountId = _userContext.CurrentAccount!.Id;
        _auditSettingsCache.SetAccount(accountId, null);
        _mockAccountProcessor
            .Setup(x => x.DeleteAccountAsync(It.IsAny<Guid>()))
            .ReturnsAsync(
                new DeleteAccountResult((DeleteAccountResultCode)deleteResultCode, string.Empty)
            );

        await _service.DeregisterAccountAsync(new DeregisterAccountRequest(accountId));

        Assert.Equal(stillCached, _auditSettingsCache.TryGetAccount(accountId, out _));
    }

    [Fact]
    public async Task DeregisterAccount_ClearsAccountFromContext_WhenSuccessAndContextMatchesAccount()
    {
        var processorResult = new DeleteAccountResult(
            DeleteAccountResultCode.Success,
            string.Empty
        );
        _mockAccountProcessor
            .Setup(x => x.DeleteAccountAsync(It.IsAny<Guid>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterAccountAsync(
            new DeregisterAccountRequest(_userContext.CurrentAccount!.Id)
        );

        Assert.Equal(DeregisterAccountResultCode.Success, result.ResultCode);
        _mockUserContextSetter.Verify(
            x =>
                x.SetUserContext(
                    It.Is<UserContext>(c =>
                        c.User!.Id == _userContext.User!.Id
                        && c.CurrentAccount == null
                        && c.AvailableAccounts.Count == 1
                        && c.AvailableAccounts[0].Id == _userContext.AvailableAccounts[0].Id
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task DeregisterAccount_ReturnsAccountNotFound_WhenAccountDoesNotExist()
    {
        var processorResult = new DeleteAccountResult(
            DeleteAccountResultCode.AccountNotFoundError,
            "Account not found"
        );
        _mockAccountProcessor
            .Setup(x => x.DeleteAccountAsync(It.IsAny<Guid>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterAccountAsync(
            new DeregisterAccountRequest(_userContext.CurrentAccount!.Id)
        );

        Assert.Equal(DeregisterAccountResultCode.AccountNotFoundError, result.ResultCode);
    }

    [Fact]
    public async Task DeregisterAccount_ReturnsUnauthorizedError_WhenUnauthorized()
    {
        var processorResult = new DeleteAccountResult(
            DeleteAccountResultCode.UnauthorizedError,
            "Unauthorized"
        );
        _mockAccountProcessor
            .Setup(x => x.DeleteAccountAsync(It.IsAny<Guid>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterAccountAsync(
            new DeregisterAccountRequest(_userContext.CurrentAccount!.Id)
        );

        Assert.Equal(DeregisterAccountResultCode.UnauthorizedError, result.ResultCode);
    }

    [Fact]
    public async Task DeregisterAccount_PurgesBeforeDeleting_ForEveryDeletion()
    {
        var order = new List<string>();
        _mockAccountClosureProcessor
            .Setup(x => x.PurgeAccountDataAsync(It.IsAny<Guid>()))
            .Callback(() => order.Add("purge"))
            .ReturnsAsync(new CloseAccountResult(CloseAccountResultCode.Success, string.Empty));
        _mockAccountProcessor
            .Setup(x => x.DeleteAccountAsync(It.IsAny<Guid>()))
            .Callback(() => order.Add("delete"))
            .ReturnsAsync(new DeleteAccountResult(DeleteAccountResultCode.Success, string.Empty));

        await _service.DeregisterAccountAsync(
            new DeregisterAccountRequest(_userContext.CurrentAccount!.Id)
        );

        Assert.Equal(["purge", "delete"], order);
    }

    [Fact]
    public async Task DeregisterAccount_DeletesNothing_WhenThePurgeIsRefused()
    {
        _mockAccountClosureProcessor
            .Setup(x => x.PurgeAccountDataAsync(It.IsAny<Guid>()))
            .ReturnsAsync(
                new CloseAccountResult(CloseAccountResultCode.UnauthorizedError, "Unauthorized")
            );

        var result = await _service.DeregisterAccountAsync(
            new DeregisterAccountRequest(_userContext.CurrentAccount!.Id)
        );

        Assert.Equal(DeregisterAccountResultCode.UnauthorizedError, result.ResultCode);
        _mockAccountProcessor.Verify(x => x.DeleteAccountAsync(It.IsAny<Guid>()), Times.Never);
    }

    #endregion

    #region DeregisterAccountAccessAsync

    [Fact]
    public async Task DeregisterAccountAccess_ClearsAccountFromContext_WhenAccessIsRemoved()
    {
        _mockAccountClosureProcessor
            .Setup(x => x.RemoveAccountAccessAsync(It.IsAny<Guid>()))
            .ReturnsAsync(new CloseAccountResult(CloseAccountResultCode.Success, string.Empty));

        var result = await _service.DeregisterAccountAccessAsync(
            new DeregisterAccountAccessRequest(_userContext.CurrentAccount!.Id)
        );

        Assert.Equal(DeregisterAccountAccessResultCode.Success, result.ResultCode);
        _mockUserContextSetter.Verify(
            x => x.SetUserContext(It.Is<UserContext>(c => c.CurrentAccount == null)),
            Times.Once
        );
        _mockAuthorizationCacheClearer.Verify(x => x.ClearCache(), Times.Once);
    }

    [Fact]
    public async Task DeregisterAccountAccess_LeavesContextAlone_WhenRefused()
    {
        _mockAccountClosureProcessor
            .Setup(x => x.RemoveAccountAccessAsync(It.IsAny<Guid>()))
            .ReturnsAsync(
                new CloseAccountResult(CloseAccountResultCode.PlatformAccountError, "Platform")
            );

        var result = await _service.DeregisterAccountAccessAsync(
            new DeregisterAccountAccessRequest(_userContext.CurrentAccount!.Id)
        );

        Assert.Equal(DeregisterAccountAccessResultCode.PlatformAccountError, result.ResultCode);
        _mockUserContextSetter.Verify(x => x.SetUserContext(It.IsAny<UserContext>()), Times.Never);
    }

    #endregion

    #region DeregisterGroupAsync Tests

    [Fact]
    public async Task DeregisterGroup_ReturnsSuccess_WhenProcessorSucceeds()
    {
        var request = new DeregisterGroupRequest(Guid.CreateVersion7(), Guid.CreateVersion7());
        var processorResult = new DeleteGroupResult(DeleteGroupResultCode.Success, string.Empty);
        _mockGroupProcessor
            .Setup(x => x.DeleteGroupAsync(It.IsAny<Guid>(), It.IsAny<AccountScope>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterGroupAsync(request);

        Assert.Equal(DeregisterGroupResultCode.Success, result.ResultCode);
        _mockGroupProcessor.Verify(
            x => x.DeleteGroupAsync(request.GroupId, It.IsAny<AccountScope>()),
            Times.Once
        );
    }

    [Fact]
    public async Task DeregisterGroup_ReturnsGroupNotFound_WhenGroupDoesNotExist()
    {
        var request = new DeregisterGroupRequest(Guid.CreateVersion7(), Guid.CreateVersion7());
        var processorResult = new DeleteGroupResult(
            DeleteGroupResultCode.GroupNotFoundError,
            "Group not found"
        );
        _mockGroupProcessor
            .Setup(x => x.DeleteGroupAsync(It.IsAny<Guid>(), It.IsAny<AccountScope>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterGroupAsync(request);

        Assert.Equal(DeregisterGroupResultCode.GroupNotFoundError, result.ResultCode);
    }

    [Fact]
    public async Task DeregisterGroup_ReturnsGroupHasSoleOwnersError_WhenGroupHasSoleOwners()
    {
        var request = new DeregisterGroupRequest(Guid.CreateVersion7(), Guid.CreateVersion7());
        var processorResult = new DeleteGroupResult(
            DeleteGroupResultCode.GroupHasSoleOwnersError,
            "Group has sole owners"
        );
        _mockGroupProcessor
            .Setup(x => x.DeleteGroupAsync(It.IsAny<Guid>(), It.IsAny<AccountScope>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterGroupAsync(request);

        Assert.Equal(DeregisterGroupResultCode.GroupHasSoleOwnersError, result.ResultCode);
    }

    [Fact]
    public async Task DeregisterGroup_ReturnsUnauthorizedError_WhenUnauthorized()
    {
        var request = new DeregisterGroupRequest(Guid.CreateVersion7(), Guid.CreateVersion7());
        var processorResult = new DeleteGroupResult(
            DeleteGroupResultCode.UnauthorizedError,
            "Unauthorized"
        );
        _mockGroupProcessor
            .Setup(x => x.DeleteGroupAsync(It.IsAny<Guid>(), It.IsAny<AccountScope>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterGroupAsync(request);

        Assert.Equal(DeregisterGroupResultCode.UnauthorizedError, result.ResultCode);
    }

    [Fact]
    public async Task DeregisterGroup_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() => _service.DeregisterGroupAsync(null!));

        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    #endregion

    #region DeregisterRoleAsync Tests

    [Fact]
    public async Task DeregisterRole_ReturnsSuccess_WhenProcessorSucceeds()
    {
        var request = new DeregisterRoleRequest(Guid.CreateVersion7(), Guid.CreateVersion7());
        var processorResult = new DeleteRoleResult(DeleteRoleResultCode.Success, string.Empty);
        _mockRoleProcessor
            .Setup(x => x.DeleteRoleAsync(It.IsAny<Guid>(), It.IsAny<AccountScope>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterRoleAsync(request);

        Assert.Equal(DeregisterRoleResultCode.Success, result.ResultCode);
        _mockRoleProcessor.Verify(
            x => x.DeleteRoleAsync(request.RoleId, It.IsAny<AccountScope>()),
            Times.Once
        );
    }

    [Fact]
    public async Task DeregisterRole_ReturnsRoleNotFound_WhenRoleDoesNotExist()
    {
        var request = new DeregisterRoleRequest(Guid.CreateVersion7(), Guid.CreateVersion7());
        var processorResult = new DeleteRoleResult(
            DeleteRoleResultCode.RoleNotFoundError,
            "Role not found"
        );
        _mockRoleProcessor
            .Setup(x => x.DeleteRoleAsync(It.IsAny<Guid>(), It.IsAny<AccountScope>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterRoleAsync(request);

        Assert.Equal(DeregisterRoleResultCode.RoleNotFoundError, result.ResultCode);
    }

    [Fact]
    public async Task DeregisterRole_ReturnsSystemDefinedRoleError_WhenRoleIsSystemDefined()
    {
        var request = new DeregisterRoleRequest(Guid.CreateVersion7(), Guid.CreateVersion7());
        var processorResult = new DeleteRoleResult(
            DeleteRoleResultCode.SystemDefinedRoleError,
            "Role is system defined"
        );
        _mockRoleProcessor
            .Setup(x => x.DeleteRoleAsync(It.IsAny<Guid>(), It.IsAny<AccountScope>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterRoleAsync(request);

        Assert.Equal(DeregisterRoleResultCode.SystemDefinedRoleError, result.ResultCode);
    }

    [Fact]
    public async Task DeregisterRole_ReturnsUnauthorizedError_WhenUnauthorized()
    {
        var request = new DeregisterRoleRequest(Guid.CreateVersion7(), Guid.CreateVersion7());
        var processorResult = new DeleteRoleResult(
            DeleteRoleResultCode.UnauthorizedError,
            "Unauthorized"
        );
        _mockRoleProcessor
            .Setup(x => x.DeleteRoleAsync(It.IsAny<Guid>(), It.IsAny<AccountScope>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterRoleAsync(request);

        Assert.Equal(DeregisterRoleResultCode.UnauthorizedError, result.ResultCode);
    }

    [Fact]
    public async Task DeregisterRole_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() => _service.DeregisterRoleAsync(null!));

        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    #endregion

    #region DeregisterPermissionAsync Tests

    [Fact]
    public async Task DeregisterPermission_ReturnsSuccess_WhenProcessorSucceeds()
    {
        var request = new DeregisterPermissionRequest(Guid.CreateVersion7(), Guid.CreateVersion7());
        var processorResult = new DeletePermissionResult(
            DeletePermissionResultCode.Success,
            string.Empty
        );
        _mockPermissionProcessor
            .Setup(x => x.DeletePermissionAsync(It.IsAny<Guid>(), It.IsAny<AccountScope>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterPermissionAsync(request);

        Assert.Equal(DeregisterPermissionResultCode.Success, result.ResultCode);
        _mockPermissionProcessor.Verify(
            x => x.DeletePermissionAsync(request.PermissionId, It.IsAny<AccountScope>()),
            Times.Once
        );
    }

    [Fact]
    public async Task DeregisterPermission_ReturnsPermissionNotFound_WhenPermissionDoesNotExist()
    {
        var request = new DeregisterPermissionRequest(Guid.CreateVersion7(), Guid.CreateVersion7());
        var processorResult = new DeletePermissionResult(
            DeletePermissionResultCode.PermissionNotFoundError,
            "Permission not found"
        );
        _mockPermissionProcessor
            .Setup(x => x.DeletePermissionAsync(It.IsAny<Guid>(), It.IsAny<AccountScope>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterPermissionAsync(request);

        Assert.Equal(DeregisterPermissionResultCode.PermissionNotFoundError, result.ResultCode);
    }

    [Fact]
    public async Task DeregisterPermission_ReturnsSystemDefinedPermissionError_WhenPermissionIsSystemDefined()
    {
        var request = new DeregisterPermissionRequest(Guid.CreateVersion7(), Guid.CreateVersion7());
        var processorResult = new DeletePermissionResult(
            DeletePermissionResultCode.SystemDefinedPermissionError,
            "Permission is system defined"
        );
        _mockPermissionProcessor
            .Setup(x => x.DeletePermissionAsync(It.IsAny<Guid>(), It.IsAny<AccountScope>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterPermissionAsync(request);

        Assert.Equal(
            DeregisterPermissionResultCode.SystemDefinedPermissionError,
            result.ResultCode
        );
    }

    [Fact]
    public async Task DeregisterPermission_ReturnsUnauthorizedError_WhenUnauthorized()
    {
        var request = new DeregisterPermissionRequest(Guid.CreateVersion7(), Guid.CreateVersion7());
        var processorResult = new DeletePermissionResult(
            DeletePermissionResultCode.UnauthorizedError,
            "Unauthorized"
        );
        _mockPermissionProcessor
            .Setup(x => x.DeletePermissionAsync(It.IsAny<Guid>(), It.IsAny<AccountScope>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterPermissionAsync(request);

        Assert.Equal(DeregisterPermissionResultCode.UnauthorizedError, result.ResultCode);
    }

    [Fact]
    public async Task DeregisterPermission_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() => _service.DeregisterPermissionAsync(null!));

        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    #endregion

    #region DeregisterUserFromAccountAsync Tests

    [Fact]
    public async Task DeregisterUserFromAccount_ReturnsSuccess_WhenProcessorSucceeds()
    {
        var request = new DeregisterUserFromAccountRequest(
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveUserFromAccountResult(
            RemoveUserFromAccountResultCode.Success,
            string.Empty
        );
        _mockAccountProcessor
            .Setup(x => x.RemoveUserFromAccountAsync(It.IsAny<RemoveUserFromAccountRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterUserFromAccountAsync(request);

        Assert.Equal(DeregisterUserFromAccountResultCode.Success, result.ResultCode);
        _mockAccountProcessor.Verify(
            x =>
                x.RemoveUserFromAccountAsync(
                    It.Is<RemoveUserFromAccountRequest>(r =>
                        r.UserId == request.UserId && r.AccountId == request.AccountId
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task DeregisterUserFromAccount_ClearsCurrentAccountAndAuthorizationCache_WhenCurrentUserRemovesSelf()
    {
        var request = new DeregisterUserFromAccountRequest(
            _userContext.User!.Id,
            _userContext.CurrentAccount!.Id
        );
        var processorResult = new RemoveUserFromAccountResult(
            RemoveUserFromAccountResultCode.Success,
            string.Empty
        );
        _mockAccountProcessor
            .Setup(x => x.RemoveUserFromAccountAsync(It.IsAny<RemoveUserFromAccountRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterUserFromAccountAsync(request);

        Assert.Equal(DeregisterUserFromAccountResultCode.Success, result.ResultCode);
        _mockUserContextSetter.Verify(
            x =>
                x.SetUserContext(
                    It.Is<UserContext>(c =>
                        c.User!.Id == _userContext.User!.Id
                        && c.CurrentAccount == null
                        && c.AvailableAccounts.Count == 1
                        && c.AvailableAccounts.All(a => a.Id != request.AccountId)
                    )
                ),
            Times.Once
        );
        _mockAuthorizationCacheClearer.Verify(x => x.ClearCache(), Times.Once);
    }

    [Fact]
    public async Task DeregisterUserFromAccount_DoesNotMutateContext_WhenRemovingDifferentUser()
    {
        var request = new DeregisterUserFromAccountRequest(
            Guid.CreateVersion7(),
            _userContext.CurrentAccount!.Id
        );
        var processorResult = new RemoveUserFromAccountResult(
            RemoveUserFromAccountResultCode.Success,
            string.Empty
        );
        _mockAccountProcessor
            .Setup(x => x.RemoveUserFromAccountAsync(It.IsAny<RemoveUserFromAccountRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterUserFromAccountAsync(request);

        Assert.Equal(DeregisterUserFromAccountResultCode.Success, result.ResultCode);
        _mockUserContextSetter.Verify(x => x.SetUserContext(It.IsAny<UserContext>()), Times.Never);
        _mockAuthorizationCacheClearer.Verify(x => x.ClearCache(), Times.Never);
    }

    [Fact]
    public async Task DeregisterUserFromAccount_ReturnsUserNotFound_WhenUserDoesNotExist()
    {
        var request = new DeregisterUserFromAccountRequest(
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveUserFromAccountResult(
            RemoveUserFromAccountResultCode.UserNotFoundError,
            "User not found"
        );
        _mockAccountProcessor
            .Setup(x => x.RemoveUserFromAccountAsync(It.IsAny<RemoveUserFromAccountRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterUserFromAccountAsync(request);

        Assert.Equal(DeregisterUserFromAccountResultCode.UserNotFoundError, result.ResultCode);
    }

    [Fact]
    public async Task DeregisterUserFromAccount_ReturnsAccountNotFound_WhenAccountDoesNotExist()
    {
        var request = new DeregisterUserFromAccountRequest(
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveUserFromAccountResult(
            RemoveUserFromAccountResultCode.AccountNotFoundError,
            "Account not found"
        );
        _mockAccountProcessor
            .Setup(x => x.RemoveUserFromAccountAsync(It.IsAny<RemoveUserFromAccountRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterUserFromAccountAsync(request);

        Assert.Equal(DeregisterUserFromAccountResultCode.AccountNotFoundError, result.ResultCode);
    }

    [Fact]
    public async Task DeregisterUserFromAccount_ReturnsUserNotInAccount_WhenUserNotInAccount()
    {
        var request = new DeregisterUserFromAccountRequest(
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveUserFromAccountResult(
            RemoveUserFromAccountResultCode.UserNotInAccountError,
            "User not in account"
        );
        _mockAccountProcessor
            .Setup(x => x.RemoveUserFromAccountAsync(It.IsAny<RemoveUserFromAccountRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterUserFromAccountAsync(request);

        Assert.Equal(DeregisterUserFromAccountResultCode.UserNotInAccountError, result.ResultCode);
    }

    [Fact]
    public async Task DeregisterUserFromAccount_ReturnsSoleOwnerError_WhenUserIsSoleOwner()
    {
        var request = new DeregisterUserFromAccountRequest(
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveUserFromAccountResult(
            RemoveUserFromAccountResultCode.UserIsSoleOwnerError,
            "User is sole owner"
        );
        _mockAccountProcessor
            .Setup(x => x.RemoveUserFromAccountAsync(It.IsAny<RemoveUserFromAccountRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterUserFromAccountAsync(request);

        Assert.Equal(DeregisterUserFromAccountResultCode.UserIsSoleOwnerError, result.ResultCode);
    }

    [Fact]
    public async Task DeregisterUserFromAccount_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() => _service.DeregisterUserFromAccountAsync(null!));

        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    #endregion

    #region DeregisterUsersFromGroupAsync Tests

    [Fact]
    public async Task DeregisterUsersFromGroup_ReturnsSuccess_WhenProcessorSucceeds()
    {
        var request = new DeregisterUsersFromGroupRequest(
            [Guid.CreateVersion7(), Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveUsersFromGroupResult(
            RemoveUsersFromGroupResultCode.Success,
            string.Empty,
            2,
            []
        );
        _mockGroupProcessor
            .Setup(x => x.RemoveUsersFromGroupAsync(It.IsAny<RemoveUsersFromGroupRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterUsersFromGroupAsync(request);

        Assert.Equal(DeregisterUsersFromGroupResultCode.Success, result.ResultCode);
        Assert.Equal(2, result.RemovedUserCount);
        _mockGroupProcessor.Verify(
            x =>
                x.RemoveUsersFromGroupAsync(
                    It.Is<RemoveUsersFromGroupRequest>(r =>
                        r.UserIds.SequenceEqual(new[] { request.UserIds[0], request.UserIds[1] })
                        && r.GroupId == request.GroupId
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task DeregisterUsersFromGroup_ReturnsPartialSuccess_WhenSomeUsersNotInGroup()
    {
        var invalid = Guid.CreateVersion7();
        var request = new DeregisterUsersFromGroupRequest(
            [Guid.CreateVersion7(), Guid.CreateVersion7(), invalid],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveUsersFromGroupResult(
            RemoveUsersFromGroupResultCode.PartialSuccess,
            "Some users not in group",
            2,
            [invalid]
        );
        _mockGroupProcessor
            .Setup(x => x.RemoveUsersFromGroupAsync(It.IsAny<RemoveUsersFromGroupRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterUsersFromGroupAsync(request);

        Assert.Equal(DeregisterUsersFromGroupResultCode.PartialSuccess, result.ResultCode);
        Assert.Equal(2, result.RemovedUserCount);
        Assert.Contains(invalid, result.InvalidUserIds);
    }

    [Fact]
    public async Task DeregisterUsersFromGroup_ReturnsGroupNotFound_WhenGroupDoesNotExist()
    {
        var request = new DeregisterUsersFromGroupRequest(
            [Guid.CreateVersion7(), Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveUsersFromGroupResult(
            RemoveUsersFromGroupResultCode.GroupNotFoundError,
            "Group not found",
            0,
            request.UserIds
        );
        _mockGroupProcessor
            .Setup(x => x.RemoveUsersFromGroupAsync(It.IsAny<RemoveUsersFromGroupRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterUsersFromGroupAsync(request);

        Assert.Equal(DeregisterUsersFromGroupResultCode.GroupNotFoundError, result.ResultCode);
    }

    [Fact]
    public async Task DeregisterUsersFromGroup_ReturnsUserIsSoleOwnerError_WhenUsersAreSoleOwners()
    {
        var soleOwnerID = Guid.CreateVersion7();
        var request = new DeregisterUsersFromGroupRequest(
            [soleOwnerID, Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveUsersFromGroupResult(
            RemoveUsersFromGroupResultCode.UserIsSoleOwnerError,
            "Users are sole owners",
            0,
            [],
            [soleOwnerID]
        );
        _mockGroupProcessor
            .Setup(x => x.RemoveUsersFromGroupAsync(It.IsAny<RemoveUsersFromGroupRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterUsersFromGroupAsync(request);

        Assert.Equal(DeregisterUsersFromGroupResultCode.UserIsSoleOwnerError, result.ResultCode);
        Assert.Contains(soleOwnerID, result.SoleOwnerUserIds);
    }

    [Fact]
    public async Task DeregisterUsersFromGroup_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() => _service.DeregisterUsersFromGroupAsync(null!));

        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    #endregion

    #region DeregisterRolesFromGroupAsync Tests

    [Fact]
    public async Task DeregisterRolesFromGroup_ReturnsSuccess_WhenProcessorSucceeds()
    {
        var request = new DeregisterRolesFromGroupRequest(
            [Guid.CreateVersion7(), Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveRolesFromGroupResult(
            RemoveRolesFromGroupResultCode.Success,
            string.Empty,
            2,
            []
        );
        _mockGroupProcessor
            .Setup(x => x.RemoveRolesFromGroupAsync(It.IsAny<RemoveRolesFromGroupRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterRolesFromGroupAsync(request);

        Assert.Equal(DeregisterRolesFromGroupResultCode.Success, result.ResultCode);
        Assert.Equal(2, result.RemovedRoleCount);
        _mockGroupProcessor.Verify(
            x =>
                x.RemoveRolesFromGroupAsync(
                    It.Is<RemoveRolesFromGroupRequest>(r =>
                        r.RoleIds.SequenceEqual(new[] { request.RoleIds[0], request.RoleIds[1] })
                        && r.GroupId == request.GroupId
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task DeregisterRolesFromGroup_ReturnsPartialSuccess_WhenSomeRolesNotInGroup()
    {
        var invalid = Guid.CreateVersion7();
        var request = new DeregisterRolesFromGroupRequest(
            [Guid.CreateVersion7(), Guid.CreateVersion7(), invalid],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveRolesFromGroupResult(
            RemoveRolesFromGroupResultCode.PartialSuccess,
            "Some roles not in group",
            2,
            [invalid]
        );
        _mockGroupProcessor
            .Setup(x => x.RemoveRolesFromGroupAsync(It.IsAny<RemoveRolesFromGroupRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterRolesFromGroupAsync(request);

        Assert.Equal(DeregisterRolesFromGroupResultCode.PartialSuccess, result.ResultCode);
        Assert.Equal(2, result.RemovedRoleCount);
        Assert.Contains(invalid, result.InvalidRoleIds);
    }

    [Fact]
    public async Task DeregisterRolesFromGroup_ReturnsGroupNotFound_WhenGroupDoesNotExist()
    {
        var request = new DeregisterRolesFromGroupRequest(
            [Guid.CreateVersion7(), Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveRolesFromGroupResult(
            RemoveRolesFromGroupResultCode.GroupNotFoundError,
            "Group not found",
            0,
            request.RoleIds
        );
        _mockGroupProcessor
            .Setup(x => x.RemoveRolesFromGroupAsync(It.IsAny<RemoveRolesFromGroupRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterRolesFromGroupAsync(request);

        Assert.Equal(DeregisterRolesFromGroupResultCode.GroupNotFoundError, result.ResultCode);
        Assert.Equal(request.RoleIds, result.InvalidRoleIds);
    }

    [Fact]
    public async Task DeregisterRolesFromGroup_ReturnsInvalidRoleIdsError_WhenAllRoleIdsInvalid()
    {
        var request = new DeregisterRolesFromGroupRequest(
            [Guid.CreateVersion7(), Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveRolesFromGroupResult(
            RemoveRolesFromGroupResultCode.InvalidRoleIdsError,
            "All role ids invalid",
            0,
            request.RoleIds
        );
        _mockGroupProcessor
            .Setup(x => x.RemoveRolesFromGroupAsync(It.IsAny<RemoveRolesFromGroupRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterRolesFromGroupAsync(request);

        Assert.Equal(DeregisterRolesFromGroupResultCode.InvalidRoleIdsError, result.ResultCode);
        Assert.Equal(request.RoleIds, result.InvalidRoleIds);
    }

    [Fact]
    public async Task DeregisterRolesFromGroup_ReturnsOwnerRoleRemovalBlockedError_WhenOwnerRoleRemovalBlocked()
    {
        var blockedId = Guid.CreateVersion7();
        var request = new DeregisterRolesFromGroupRequest(
            [blockedId, Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveRolesFromGroupResult(
            RemoveRolesFromGroupResultCode.OwnerRoleRemovalBlockedError,
            "Owner role removal blocked",
            0,
            [],
            [blockedId]
        );
        _mockGroupProcessor
            .Setup(x => x.RemoveRolesFromGroupAsync(It.IsAny<RemoveRolesFromGroupRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterRolesFromGroupAsync(request);

        Assert.Equal(
            DeregisterRolesFromGroupResultCode.OwnerRoleRemovalBlockedError,
            result.ResultCode
        );
        Assert.Contains(blockedId, result.BlockedOwnerRoleIds);
    }

    [Fact]
    public async Task DeregisterRolesFromGroup_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() => _service.DeregisterRolesFromGroupAsync(null!));

        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    #endregion

    #region DeregisterRolesFromUserAsync Tests

    [Fact]
    public async Task DeregisterRolesFromUser_ReturnsSuccess_WhenProcessorSucceeds()
    {
        var request = new DeregisterRolesFromUserRequest(
            [Guid.CreateVersion7(), Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveRolesFromUserResult(
            RemoveRolesFromUserResultCode.Success,
            string.Empty,
            2,
            []
        );
        _mockUserProcessor
            .Setup(x => x.RemoveRolesFromUserAsync(It.IsAny<RemoveRolesFromUserRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterRolesFromUserAsync(request);

        Assert.Equal(DeregisterRolesFromUserResultCode.Success, result.ResultCode);
        Assert.Equal(2, result.RemovedRoleCount);
        _mockUserProcessor.Verify(
            x =>
                x.RemoveRolesFromUserAsync(
                    It.Is<RemoveRolesFromUserRequest>(r =>
                        r.RoleIds.SequenceEqual(new[] { request.RoleIds[0], request.RoleIds[1] })
                        && r.UserId == request.UserId
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task DeregisterRolesFromUser_ReturnsPartialSuccess_WhenSomeRolesNotAssigned()
    {
        var invalid = Guid.CreateVersion7();
        var request = new DeregisterRolesFromUserRequest(
            [Guid.CreateVersion7(), Guid.CreateVersion7(), invalid],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveRolesFromUserResult(
            RemoveRolesFromUserResultCode.PartialSuccess,
            "Some roles not assigned",
            2,
            [invalid]
        );
        _mockUserProcessor
            .Setup(x => x.RemoveRolesFromUserAsync(It.IsAny<RemoveRolesFromUserRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterRolesFromUserAsync(request);

        Assert.Equal(DeregisterRolesFromUserResultCode.PartialSuccess, result.ResultCode);
        Assert.Equal(2, result.RemovedRoleCount);
        Assert.Contains(invalid, result.InvalidRoleIds);
    }

    [Fact]
    public async Task DeregisterRolesFromUser_ReturnsUserNotFound_WhenUserDoesNotExist()
    {
        var request = new DeregisterRolesFromUserRequest(
            [Guid.CreateVersion7(), Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveRolesFromUserResult(
            RemoveRolesFromUserResultCode.UserNotFoundError,
            "User not found",
            0,
            request.RoleIds
        );
        _mockUserProcessor
            .Setup(x => x.RemoveRolesFromUserAsync(It.IsAny<RemoveRolesFromUserRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterRolesFromUserAsync(request);

        Assert.Equal(DeregisterRolesFromUserResultCode.UserNotFoundError, result.ResultCode);
        Assert.Equal(request.RoleIds, result.InvalidRoleIds);
    }

    [Fact]
    public async Task DeregisterRolesFromUser_ReturnsInvalidRoleIdsError_WhenAllRoleIdsInvalid()
    {
        var request = new DeregisterRolesFromUserRequest(
            [Guid.CreateVersion7(), Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveRolesFromUserResult(
            RemoveRolesFromUserResultCode.InvalidRoleIdsError,
            "All role ids invalid",
            0,
            request.RoleIds
        );
        _mockUserProcessor
            .Setup(x => x.RemoveRolesFromUserAsync(It.IsAny<RemoveRolesFromUserRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterRolesFromUserAsync(request);

        Assert.Equal(DeregisterRolesFromUserResultCode.InvalidRoleIdsError, result.ResultCode);
        Assert.Equal(request.RoleIds, result.InvalidRoleIds);
    }

    [Fact]
    public async Task DeregisterRolesFromUser_ReturnsUserIsSoleOwnerError_WhenUserIsSoleOwner()
    {
        var soleOwnerRoleId = Guid.CreateVersion7();
        var request = new DeregisterRolesFromUserRequest(
            [soleOwnerRoleId, Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemoveRolesFromUserResult(
            RemoveRolesFromUserResultCode.UserIsSoleOwnerError,
            "User is sole owner",
            0,
            [],
            [soleOwnerRoleId]
        );
        _mockUserProcessor
            .Setup(x => x.RemoveRolesFromUserAsync(It.IsAny<RemoveRolesFromUserRequest>()))
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterRolesFromUserAsync(request);

        Assert.Equal(DeregisterRolesFromUserResultCode.UserIsSoleOwnerError, result.ResultCode);
        Assert.Contains(soleOwnerRoleId, result.BlockedOwnerRoleIds);
    }

    [Fact]
    public async Task DeregisterRolesFromUser_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() => _service.DeregisterRolesFromUserAsync(null!));

        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    #endregion

    #region DeregisterPermissionsFromRoleAsync Tests

    [Fact]
    public async Task DeregisterPermissionsFromRole_ReturnsSuccess_WhenProcessorSucceeds()
    {
        var request = new DeregisterPermissionsFromRoleRequest(
            [Guid.CreateVersion7(), Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemovePermissionsFromRoleResult(
            RemovePermissionsFromRoleResultCode.Success,
            string.Empty,
            2,
            []
        );
        _mockRoleProcessor
            .Setup(x =>
                x.RemovePermissionsFromRoleAsync(It.IsAny<RemovePermissionsFromRoleRequest>())
            )
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterPermissionsFromRoleAsync(request);

        Assert.Equal(DeregisterPermissionsFromRoleResultCode.Success, result.ResultCode);
        Assert.Equal(2, result.RemovedPermissionCount);
        _mockRoleProcessor.Verify(
            x =>
                x.RemovePermissionsFromRoleAsync(
                    It.Is<RemovePermissionsFromRoleRequest>(r =>
                        r.PermissionIds.SequenceEqual(
                            new[] { request.PermissionIds[0], request.PermissionIds[1] }
                        )
                        && r.RoleId == request.RoleId
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task DeregisterPermissionsFromRole_ReturnsPartialSuccess_WhenSomePermissionsNotAssigned()
    {
        var invalid = Guid.CreateVersion7();
        var request = new DeregisterPermissionsFromRoleRequest(
            [Guid.CreateVersion7(), Guid.CreateVersion7(), invalid],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemovePermissionsFromRoleResult(
            RemovePermissionsFromRoleResultCode.PartialSuccess,
            "Some permissions not assigned",
            2,
            [invalid]
        );
        _mockRoleProcessor
            .Setup(x =>
                x.RemovePermissionsFromRoleAsync(It.IsAny<RemovePermissionsFromRoleRequest>())
            )
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterPermissionsFromRoleAsync(request);

        Assert.Equal(DeregisterPermissionsFromRoleResultCode.PartialSuccess, result.ResultCode);
        Assert.Equal(2, result.RemovedPermissionCount);
        Assert.Contains(invalid, result.InvalidPermissionIds);
    }

    [Fact]
    public async Task DeregisterPermissionsFromRole_ReturnsRoleNotFound_WhenRoleDoesNotExist()
    {
        var request = new DeregisterPermissionsFromRoleRequest(
            [Guid.CreateVersion7(), Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemovePermissionsFromRoleResult(
            RemovePermissionsFromRoleResultCode.RoleNotFoundError,
            "Role not found",
            0,
            request.PermissionIds
        );
        _mockRoleProcessor
            .Setup(x =>
                x.RemovePermissionsFromRoleAsync(It.IsAny<RemovePermissionsFromRoleRequest>())
            )
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterPermissionsFromRoleAsync(request);

        Assert.Equal(DeregisterPermissionsFromRoleResultCode.RoleNotFoundError, result.ResultCode);
        Assert.Equal(request.PermissionIds, result.InvalidPermissionIds);
    }

    [Fact]
    public async Task DeregisterPermissionsFromRole_ReturnsInvalidPermissionIdsError_WhenAllPermissionIdsInvalid()
    {
        var request = new DeregisterPermissionsFromRoleRequest(
            [Guid.CreateVersion7(), Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemovePermissionsFromRoleResult(
            RemovePermissionsFromRoleResultCode.InvalidPermissionIdsError,
            "All permission ids invalid",
            0,
            request.PermissionIds
        );
        _mockRoleProcessor
            .Setup(x =>
                x.RemovePermissionsFromRoleAsync(It.IsAny<RemovePermissionsFromRoleRequest>())
            )
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterPermissionsFromRoleAsync(request);

        Assert.Equal(
            DeregisterPermissionsFromRoleResultCode.InvalidPermissionIdsError,
            result.ResultCode
        );
        Assert.Equal(request.PermissionIds, result.InvalidPermissionIds);
    }

    [Fact]
    public async Task DeregisterPermissionsFromRole_ReturnsSystemPermissionRemovalError_WhenSystemPermissionRemoval()
    {
        var systemPermissionId = Guid.CreateVersion7();
        var request = new DeregisterPermissionsFromRoleRequest(
            [systemPermissionId, Guid.CreateVersion7()],
            Guid.CreateVersion7(),
            Guid.CreateVersion7()
        );
        var processorResult = new RemovePermissionsFromRoleResult(
            RemovePermissionsFromRoleResultCode.SystemPermissionRemovalError,
            "Cannot remove system permissions from system role",
            0,
            [],
            [systemPermissionId]
        );
        _mockRoleProcessor
            .Setup(x =>
                x.RemovePermissionsFromRoleAsync(It.IsAny<RemovePermissionsFromRoleRequest>())
            )
            .ReturnsAsync(processorResult);

        var result = await _service.DeregisterPermissionsFromRoleAsync(request);

        Assert.Equal(
            DeregisterPermissionsFromRoleResultCode.SystemPermissionRemovalError,
            result.ResultCode
        );
        Assert.Contains(systemPermissionId, result.SystemPermissionIds);
    }

    [Fact]
    public async Task DeregisterPermissionsFromRole_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() =>
            _service.DeregisterPermissionsFromRoleAsync(null!)
        );

        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    #endregion

    [Fact]
    public async Task DeregisterPasskey_ChecksTheSecondFactor_ThenRemovesAndSettles()
    {
        var userId = _userContext.User!.Id;
        var passkeyId = Guid.CreateVersion7();
        _mockPasskeyProcessor
            .Setup(x => x.DeregisterPasskeyAsync(userId, passkeyId))
            .ReturnsAsync(new DeregisterPasskeyResult(DeregisterPasskeyResultCode.Success, ""));

        var result = await _service.DeregisterPasskeyAsync(new(passkeyId, "123456"));

        Assert.Equal(DeregisterPasskeyResultCode.Success, result.ResultCode);
        _mockReauthenticationProvider.Verify(
            x =>
                x.VerifySecondFactorAsync(
                    userId,
                    It.Is<SecondFactorProof>(p => p.Code == "123456")
                ),
            Times.Once
        );
        _mockSecondFactorProvider.Verify(x => x.SettleAfterRemovalAsync(userId), Times.Once);
        _mockAuthenticationProvider.Verify(
            x => x.RevokeAllUserAuthTokensAsync(userId, It.IsAny<Guid?>()),
            Times.Once
        );
    }

    [Theory]
    [InlineData(
        ReauthenticationResultCode.SecondFactorRequiredError,
        DeregisterPasskeyResultCode.SecondFactorRequiredError
    )]
    [InlineData(
        ReauthenticationResultCode.InvalidSecondFactorError,
        DeregisterPasskeyResultCode.InvalidSecondFactorError
    )]
    public async Task DeregisterPasskey_RemovesNothing_WhenTheSecondFactorFails(
        Enum reauthenticationResult,
        DeregisterPasskeyResultCode expected
    )
    {
        _mockReauthenticationProvider
            .Setup(x => x.VerifySecondFactorAsync(It.IsAny<Guid>(), It.IsAny<SecondFactorProof>()))
            .ReturnsAsync(
                new ReauthenticationResult((ReauthenticationResultCode)reauthenticationResult, "no")
            );

        var result = await _service.DeregisterPasskeyAsync(new(Guid.CreateVersion7()));

        Assert.Equal(expected, result.ResultCode);
        _mockPasskeyProcessor.VerifyNoOtherCalls();
        _mockSecondFactorProvider.VerifyNoOtherCalls();
    }
}
