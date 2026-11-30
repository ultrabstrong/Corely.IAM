using AutoFixture;
using Corely.DataAccess.Interfaces.UnitOfWork;
using Corely.IAM.Accounts.Models;
using Corely.IAM.Accounts.Processors;
using Corely.IAM.ApiKeys.Processors;
using Corely.IAM.BasicAuths.Models;
using Corely.IAM.BasicAuths.Processors;
using Corely.IAM.EmailVerifications.Processors;
using Corely.IAM.Groups.Models;
using Corely.IAM.Groups.Processors;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Models;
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
using Corely.IAM.Validators;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.UnitTests.Services;

public class RegistrationServiceTests
{
    private readonly Mock<ISecondFactorProvider> _secondFactorProviderMock = new();
    private readonly Mock<IPasskeyProcessor> _passkeyProcessorMock = new();
    private readonly Mock<IAuthenticationProvider> _mockAuthenticationProvider = new();
    private readonly ServiceFactory _serviceFactory = new();
    private readonly Fixture _fixture = new();
    private readonly Mock<IUnitOfWorkProvider> _unitOfWorkProviderMock = new();
    private readonly Mock<IAccountProcessor> _accountProcessorMock;
    private readonly Mock<IUserProcessor> _userProcessorMock;
    private readonly Mock<IBasicAuthProcessor> _basicAuthProcessorMock;
    private readonly Mock<IGroupProcessor> _groupProcessorMock;
    private readonly Mock<IRoleProcessor> _roleProcessorMock;
    private readonly Mock<IPermissionProcessor> _permissionProcessorMock;
    private readonly Mock<IUserContextProvider> _userContextProviderMock = new();
    private readonly Mock<IReauthenticationProvider> _reauthenticationProviderMock = new();
    private readonly Mock<IEmailVerificationProcessor> _emailVerificationProcessorMock = new();
    private readonly RegistrationService _registrationService;

    private CreateAccountResultCode _createAccountResultCode = CreateAccountResultCode.Success;
    private CreateUserResultCode _createUserResultCode = CreateUserResultCode.Success;
    private CreateBasicAuthResultCode _createBasicAuthResultCode =
        CreateBasicAuthResultCode.Success;
    private CreateGroupResultCode _createGroupResultCode = CreateGroupResultCode.Success;
    private CreateRoleResultCode _createRoleResultCode = CreateRoleResultCode.Success;
    private CreatePermissionResultCode _createPermissionResultCode =
        CreatePermissionResultCode.Success;
    private AddUserToAccountResultCode _addUserToAccountResultCode =
        AddUserToAccountResultCode.Success;

    private AddUsersToGroupResult _addUsersToGroupResult = new(
        AddUsersToGroupResultCode.Success,
        string.Empty,
        0
    );
    private AssignRolesToGroupResult _assignRolesToGroupResult = new(
        AssignRolesToGroupResultCode.Success,
        string.Empty,
        0
    );
    private AssignRolesToUserResult _assignRolesToUserResult = new(
        AssignRolesToUserResultCode.Success,
        string.Empty,
        0
    );
    private AssignPermissionsToRoleResult _assignPermissionsToRoleResult = new(
        AssignPermissionsToRoleResultCode.Success,
        string.Empty,
        0
    );

    public RegistrationServiceTests()
    {
        _accountProcessorMock = GetMockAccountProcessor();
        _userProcessorMock = GetMockUserProcessor();
        _basicAuthProcessorMock = GetMockBasicAuthProcessor();
        _groupProcessorMock = GetMockGroupProcessor();
        _roleProcessorMock = GetMockRoleProcessor();
        _permissionProcessorMock = GetMockPermissionProcessor();

        _userContextProviderMock
            .Setup(x => x.GetUserContext())
            .Returns(
                new UserContext(
                    new User() { Id = Guid.CreateVersion7() },
                    new Account() { Id = Guid.CreateVersion7() },
                    "test-device",
                    []
                )
            );

        _registrationService = new RegistrationService(
            _serviceFactory.GetRequiredService<ILogger<RegistrationService>>(),
            _accountProcessorMock.Object,
            _userProcessorMock.Object,
            _basicAuthProcessorMock.Object,
            _groupProcessorMock.Object,
            _roleProcessorMock.Object,
            _permissionProcessorMock.Object,
            new Mock<IApiKeyProcessor>().Object,
            _userContextProviderMock.Object,
            new Mock<IUserContextSetter>().Object,
            _reauthenticationProviderMock.Object,
            _serviceFactory.GetRequiredService<IValidationProvider>(),
            _unitOfWorkProviderMock.Object,
            _mockAuthenticationProvider.Object,
            _emailVerificationProcessorMock.Object,
            TimeProvider.System,
            _passkeyProcessorMock.Object,
            _secondFactorProviderMock.Object
        );
    }

    private Mock<IAccountProcessor> GetMockAccountProcessor()
    {
        var mock = new Mock<IAccountProcessor>();

        mock.Setup(m => m.CreateAccountAsync(It.IsAny<CreateAccountRequest>()))
            .ReturnsAsync(() =>
                new CreateAccountResult(
                    _createAccountResultCode,
                    string.Empty,
                    Guid.CreateVersion7()
                )
            );

        mock.Setup(m => m.AddUserToAccountAsync(It.IsAny<AddUserToAccountRequest>()))
            .ReturnsAsync(() =>
                new AddUserToAccountResult(_addUserToAccountResultCode, string.Empty)
            );

        return mock;
    }

    private Mock<IUserProcessor> GetMockUserProcessor()
    {
        var mock = new Mock<IUserProcessor>();

        mock.Setup(m => m.CreateUserAsync(It.IsAny<CreateUserRequest>()))
            .ReturnsAsync(() =>
                new CreateUserResult(_createUserResultCode, string.Empty, _fixture.Create<Guid>())
            );

        mock.Setup(m => m.AssignRolesToUserAsync(It.IsAny<AssignRolesToUserRequest>()))
            .ReturnsAsync(() => _assignRolesToUserResult);

        mock.Setup(m =>
                m.AssignOwnerRolesToUserAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>())
            )
            .ReturnsAsync(() => _assignRolesToUserResult);

        return mock;
    }

    private Mock<IBasicAuthProcessor> GetMockBasicAuthProcessor()
    {
        var mock = new Mock<IBasicAuthProcessor>();

        mock.Setup(m => m.CreateBasicAuthAsync(It.IsAny<CreateBasicAuthRequest>()))
            .ReturnsAsync(() =>
                new CreateBasicAuthResult(
                    _createBasicAuthResultCode,
                    string.Empty,
                    Guid.CreateVersion7()
                )
            );

        return mock;
    }

    private Mock<IGroupProcessor> GetMockGroupProcessor()
    {
        var mock = new Mock<IGroupProcessor>();

        mock.Setup(m => m.CreateGroupAsync(It.IsAny<CreateGroupRequest>()))
            .ReturnsAsync(() =>
                new CreateGroupResult(_createGroupResultCode, string.Empty, Guid.CreateVersion7())
            );

        mock.Setup(m => m.AddUsersToGroupAsync(It.IsAny<AddUsersToGroupRequest>()))
            .ReturnsAsync(() => _addUsersToGroupResult);

        mock.Setup(m => m.AssignRolesToGroupAsync(It.IsAny<AssignRolesToGroupRequest>()))
            .ReturnsAsync(() => _assignRolesToGroupResult);

        return mock;
    }

    private Mock<IRoleProcessor> GetMockRoleProcessor()
    {
        var mock = new Mock<IRoleProcessor>();

        mock.Setup(m => m.CreateRoleAsync(It.IsAny<CreateRoleRequest>()))
            .ReturnsAsync(() =>
                new CreateRoleResult(_createRoleResultCode, string.Empty, Guid.CreateVersion7())
            );

        mock.Setup(m => m.CreateDefaultSystemRolesAsync(It.IsAny<Guid>()))
            .ReturnsAsync(() => new CreateDefaultSystemRolesResult(_fixture.Create<Guid>()));

        mock.Setup(m => m.GetRoleAsync(It.IsAny<string>(), It.IsAny<Guid>()))
            .ReturnsAsync(() =>
                new GetRoleResult(GetRoleResultCode.Success, string.Empty, _fixture.Create<Role>())
            );

        mock.Setup(m => m.AssignPermissionsToRoleAsync(It.IsAny<AssignPermissionsToRoleRequest>()))
            .ReturnsAsync(() => _assignPermissionsToRoleResult);

        return mock;
    }

    private Mock<IPermissionProcessor> GetMockPermissionProcessor()
    {
        var mock = new Mock<IPermissionProcessor>();

        mock.Setup(m => m.CreatePermissionAsync(It.IsAny<CreatePermissionRequest>()))
            .ReturnsAsync(() =>
                new CreatePermissionResult(
                    _createPermissionResultCode,
                    string.Empty,
                    _fixture.Create<Guid>()
                )
            );

        return mock;
    }

    [Fact]
    public async Task RegisterUser_Succeeds_WhenAllServicesSucceed()
    {
        var request = _fixture.Create<RegisterUserRequest>();

        var result = await _registrationService.RegisterUserAsync(request);

        Assert.Equal(RegisterUserResultCode.Success, result.ResultCode);

        _unitOfWorkProviderMock.Verify(
            m => m.CommitAsync(It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task RegisterUser_Fails_WhenUserProcessorFails()
    {
        _createUserResultCode = CreateUserResultCode.UserExistsError;
        var request = _fixture.Create<RegisterUserRequest>();

        var result = await _registrationService.RegisterUserAsync(request);

        Assert.Equal(RegisterUserResultCode.UserCreationError, result.ResultCode);
        _basicAuthProcessorMock.Verify(
            m => m.CreateBasicAuthAsync(It.IsAny<CreateBasicAuthRequest>()),
            Times.Never
        );
        _unitOfWorkProviderMock.Verify(
            m => m.RollbackAsync(It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task RegisterUser_Fails_WhenBasicAuthProcessorFails()
    {
        _createBasicAuthResultCode = CreateBasicAuthResultCode.BasicAuthExistsError;
        var request = _fixture.Create<RegisterUserRequest>();

        var result = await _registrationService.RegisterUserAsync(request);

        Assert.Equal(RegisterUserResultCode.BasicAuthCreationError, result.ResultCode);
        _unitOfWorkProviderMock.Verify(
            m => m.RollbackAsync(It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task RegisterUser_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() => _registrationService.RegisterUserAsync(null!));

        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    [Fact]
    public async Task RegisterAccount_Succeeds_WhenAllServicesSucceed()
    {
        var request = _fixture.Create<RegisterAccountRequest>();

        var result = await _registrationService.RegisterAccountAsync(request);

        Assert.Equal(RegisterAccountResultCode.Success, result.ResultCode);
        _roleProcessorMock.Verify(
            m => m.CreateDefaultSystemRolesAsync(It.IsAny<Guid>()),
            Times.Once
        );
        _userProcessorMock.Verify(
            m =>
                m.AssignOwnerRolesToUserAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>()),
            Times.Once
        );
        _unitOfWorkProviderMock.Verify(
            m => m.CommitAsync(It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task RegisterAccount_ReturnsAccountExistsError_WhenAccountNameIsTaken()
    {
        _createAccountResultCode = CreateAccountResultCode.AccountExistsError;
        var request = _fixture.Create<RegisterAccountRequest>();

        var result = await _registrationService.RegisterAccountAsync(request);

        Assert.Equal(RegisterAccountResultCode.AccountExistsError, result.ResultCode);
        _unitOfWorkProviderMock.Verify(
            m => m.RollbackAsync(It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task RegisterAccount_Fails_WhenAccountProcessorFails()
    {
        _createAccountResultCode = CreateAccountResultCode.ValidationError;
        var request = _fixture.Create<RegisterAccountRequest>();

        var result = await _registrationService.RegisterAccountAsync(request);

        Assert.Equal(RegisterAccountResultCode.AccountCreationError, result.ResultCode);
        _unitOfWorkProviderMock.Verify(
            m => m.RollbackAsync(It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task RegisterAccount_Fails_WhenAssignOwnerRoleFails()
    {
        _assignRolesToUserResult = new(
            AssignRolesToUserResultCode.UserNotFoundError,
            string.Empty,
            -1
        );
        var request = _fixture.Create<RegisterAccountRequest>();

        var result = await _registrationService.RegisterAccountAsync(request);

        Assert.Equal(RegisterAccountResultCode.SystemRoleAssignmentError, result.ResultCode);
        _unitOfWorkProviderMock.Verify(
            m => m.RollbackAsync(It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task RegisterAccount_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() =>
            _registrationService.RegisterAccountAsync(null!)
        );

        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    [Fact]
    public async Task RegisterUser_RefusesAConfirmedEmail_OutsideSystemContext()
    {
        var result = await _registrationService.RegisterUserAsync(
            new RegisterUserRequest("someone", "someone@example.com", "pw", EmailVerified: true)
        );

        Assert.Equal(RegisterUserResultCode.UnauthorizedError, result.ResultCode);
        _userProcessorMock.Verify(
            m => m.CreateUserAsync(It.IsAny<CreateUserRequest>()),
            Times.Never
        );
    }

    [Fact]
    public async Task RegisterAccount_Refuses_ForAnOwnerWhoMustConfirmTheirEmail()
    {
        var request = _fixture.Create<RegisterAccountRequest>();
        _emailVerificationProcessorMock
            .Setup(m => m.MustConfirmEmailAsync(request.OwnerUserId))
            .ReturnsAsync(true);

        var result = await _registrationService.RegisterAccountAsync(request);

        Assert.Equal(RegisterAccountResultCode.EmailNotVerifiedError, result.ResultCode);
        _accountProcessorMock.Verify(
            m => m.CreateAccountAsync(It.IsAny<CreateAccountRequest>()),
            Times.Never
        );
    }

    [Fact]
    public async Task RegisterUserWithAccount_Refuses_ForAUserWhoMustConfirmTheirEmail()
    {
        var request = _fixture.Create<RegisterUserWithAccountRequest>();
        _emailVerificationProcessorMock
            .Setup(m => m.MustConfirmEmailAsync(request.UserId))
            .ReturnsAsync(true);

        var result = await _registrationService.RegisterUserWithAccountAsync(request);

        Assert.Equal(RegisterUserWithAccountResultCode.EmailNotVerifiedError, result.ResultCode);
        _accountProcessorMock.Verify(
            m => m.AddUserToAccountAsync(It.IsAny<AddUserToAccountRequest>()),
            Times.Never
        );
    }

    [Fact]
    public async Task RegisterUserWithAccount_Succeeds_WhenAllServicesSucceed()
    {
        var request = _fixture.Create<RegisterUserWithAccountRequest>();

        var result = await _registrationService.RegisterUserWithAccountAsync(request);

        Assert.Equal(RegisterUserWithAccountResultCode.Success, result.ResultCode);
        _accountProcessorMock.Verify(
            m =>
                m.AddUserToAccountAsync(
                    It.Is<AddUserToAccountRequest>(r => r.UserId == request.UserId)
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task RegisterUserWithAccount_Fails_WhenUserNotFound()
    {
        _addUserToAccountResultCode = AddUserToAccountResultCode.UserNotFoundError;
        var request = _fixture.Create<RegisterUserWithAccountRequest>();

        var result = await _registrationService.RegisterUserWithAccountAsync(request);

        Assert.Equal(RegisterUserWithAccountResultCode.UserNotFoundError, result.ResultCode);
    }

    [Fact]
    public async Task RegisterUserWithAccount_Fails_WhenAccountNotFound()
    {
        _addUserToAccountResultCode = AddUserToAccountResultCode.AccountNotFoundError;
        var request = _fixture.Create<RegisterUserWithAccountRequest>();

        var result = await _registrationService.RegisterUserWithAccountAsync(request);

        Assert.Equal(RegisterUserWithAccountResultCode.AccountNotFoundError, result.ResultCode);
    }

    [Fact]
    public async Task RegisterUserWithAccount_Fails_WhenUserAlreadyInAccount()
    {
        _addUserToAccountResultCode = AddUserToAccountResultCode.UserAlreadyInAccountError;
        var request = _fixture.Create<RegisterUserWithAccountRequest>();

        var result = await _registrationService.RegisterUserWithAccountAsync(request);

        Assert.Equal(
            RegisterUserWithAccountResultCode.UserAlreadyInAccountError,
            result.ResultCode
        );
    }

    [Fact]
    public async Task RegisterUserWithAccount_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() =>
            _registrationService.RegisterUserWithAccountAsync(null!)
        );

        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    [Fact]
    public async Task RegisterGroup_Succeeds_WhenAllServicesSucceed()
    {
        var request = _fixture.Create<RegisterGroupRequest>();
        var result = await _registrationService.RegisterGroupAsync(request);
        Assert.Equal(CreateGroupResultCode.Success, result.ResultCode);
    }

    [Theory]
    [InlineData(CreateGroupResultCode.GroupExistsError)]
    [InlineData(CreateGroupResultCode.AccountNotFoundError)]
    public async Task RegisterGroup_Fails_WhenGroupProcessorFails(
        CreateGroupResultCode createGroupResultCode
    )
    {
        _createGroupResultCode = createGroupResultCode;
        var request = _fixture.Create<RegisterGroupRequest>();

        var result = await _registrationService.RegisterGroupAsync(request);

        Assert.Equal(createGroupResultCode, result.ResultCode);
    }

    [Fact]
    public async Task RegisterGroup_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() => _registrationService.RegisterGroupAsync(null!));
        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    [Fact]
    public async Task RegisterRole_Succeeds_WhenAllServicesSucceed()
    {
        var request = _fixture.Create<RegisterRoleRequest>();
        var result = await _registrationService.RegisterRoleAsync(request);
        Assert.Equal(CreateRoleResultCode.Success, result.ResultCode);
    }

    [Theory]
    [InlineData(CreateRoleResultCode.RoleExistsError)]
    [InlineData(CreateRoleResultCode.AccountNotFoundError)]
    public async Task RegisterRole_Fails_WhenRoleProcessorFails(
        CreateRoleResultCode createRoleResultCode
    )
    {
        _createRoleResultCode = createRoleResultCode;
        var request = _fixture.Create<RegisterRoleRequest>();
        var result = await _registrationService.RegisterRoleAsync(request);
        Assert.Equal(createRoleResultCode, result.ResultCode);
    }

    [Fact]
    public async Task RegisterRole_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() => _registrationService.RegisterRoleAsync(null!));
        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    [Fact]
    public async Task RegisterPermission_Succeeds_WhenAllServicesSucceed()
    {
        var request = _fixture.Create<RegisterPermissionRequest>();
        var result = await _registrationService.RegisterPermissionAsync(request);
        Assert.Equal(CreatePermissionResultCode.Success, result.ResultCode);
    }

    [Theory]
    [InlineData(CreatePermissionResultCode.PermissionExistsError)]
    [InlineData(CreatePermissionResultCode.AccountNotFoundError)]
    public async Task RegisterPermission_Fails_WhenPermissionProcessorFails(
        CreatePermissionResultCode createPermissionResultCode
    )
    {
        _createPermissionResultCode = createPermissionResultCode;
        var request = _fixture.Create<RegisterPermissionRequest>();
        var result = await _registrationService.RegisterPermissionAsync(request);
        Assert.Equal(createPermissionResultCode, result.ResultCode);
    }

    [Fact]
    public async Task RegisterPermission_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() =>
            _registrationService.RegisterPermissionAsync(null!)
        );
        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    [Fact]
    public async Task RegisterUsersWithGroup_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() =>
            _registrationService.RegisterUsersWithGroupAsync(null!)
        );
        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    [Fact]
    public async Task RegisterUsersWithGroup_Succeeds_WhenAllServicesSucceed()
    {
        var request = _fixture.Create<RegisterUsersWithGroupRequest>();
        _addUsersToGroupResult = _fixture.Create<AddUsersToGroupResult>() with
        {
            ResultCode = AddUsersToGroupResultCode.Success,
        };

        var result = await _registrationService.RegisterUsersWithGroupAsync(request);

        Assert.Equal(AddUsersToGroupResultCode.Success, result.ResultCode);
        Assert.Equal(_addUsersToGroupResult.Message, result.Message);
        Assert.Equal(_addUsersToGroupResult.AddedUserCount, result.RegisteredUserCount);
        Assert.Equal(_addUsersToGroupResult.InvalidUserIds.Count, result.InvalidUserIds.Count);
    }

    [Fact]
    public async Task RegisterUsersWithGroup_Fails_WhenGroupProcessorFails()
    {
        var request = _fixture.Create<RegisterUsersWithGroupRequest>();
        _addUsersToGroupResult = _fixture.Create<AddUsersToGroupResult>() with
        {
            ResultCode = AddUsersToGroupResultCode.GroupNotFoundError,
        };

        var result = await _registrationService.RegisterUsersWithGroupAsync(request);

        Assert.Equal(AddUsersToGroupResultCode.GroupNotFoundError, result.ResultCode);
        Assert.Equal(_addUsersToGroupResult.Message, result.Message);
        Assert.Equal(_addUsersToGroupResult.AddedUserCount, result.RegisteredUserCount);
        Assert.Equal(_addUsersToGroupResult.InvalidUserIds.Count, result.InvalidUserIds.Count);
    }

    [Fact]
    public async Task RegisterRolesWithGroup_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() =>
            _registrationService.RegisterRolesWithGroupAsync(null!)
        );
        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    [Fact]
    public async Task RegisterRolesWithGroup_Succeeds_WhenAllServicesSucceed()
    {
        var request = _fixture.Create<RegisterRolesWithGroupRequest>();
        _assignRolesToGroupResult = _fixture.Create<AssignRolesToGroupResult>() with
        {
            ResultCode = AssignRolesToGroupResultCode.Success,
        };

        var result = await _registrationService.RegisterRolesWithGroupAsync(request);

        Assert.Equal(AssignRolesToGroupResultCode.Success, result.ResultCode);
        Assert.Equal(_assignRolesToGroupResult.Message, result.Message);
        Assert.Equal(_assignRolesToGroupResult.AddedRoleCount, result.RegisteredRoleCount);
        Assert.Equal(_assignRolesToGroupResult.InvalidRoleIds.Count, result.InvalidRoleIds.Count);
    }

    [Fact]
    public async Task RegisterRolesWithGroup_Fails_WhenGroupProcessorFails()
    {
        var request = _fixture.Create<RegisterRolesWithGroupRequest>();
        _assignRolesToGroupResult = _fixture.Create<AssignRolesToGroupResult>() with
        {
            ResultCode = AssignRolesToGroupResultCode.GroupNotFoundError,
        };

        var result = await _registrationService.RegisterRolesWithGroupAsync(request);

        Assert.Equal(AssignRolesToGroupResultCode.GroupNotFoundError, result.ResultCode);
        Assert.Equal(_assignRolesToGroupResult.Message, result.Message);
        Assert.Equal(_assignRolesToGroupResult.AddedRoleCount, result.RegisteredRoleCount);
        Assert.Equal(_assignRolesToGroupResult.InvalidRoleIds.Count, result.InvalidRoleIds.Count);
    }

    [Fact]
    public async Task RegisterRolesWithUser_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() =>
            _registrationService.RegisterRolesWithUserAsync(null!)
        );
        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    [Fact]
    public async Task RegisterRolesWithUser_Succeeds_WhenAllServicesSucceed()
    {
        var request = _fixture.Create<RegisterRolesWithUserRequest>();
        _assignRolesToUserResult = _fixture.Create<AssignRolesToUserResult>() with
        {
            ResultCode = AssignRolesToUserResultCode.Success,
        };

        var result = await _registrationService.RegisterRolesWithUserAsync(request);

        Assert.Equal(AssignRolesToUserResultCode.Success, result.ResultCode);
        Assert.Equal(_assignRolesToUserResult.Message, result.Message);
        Assert.Equal(_assignRolesToUserResult.AddedRoleCount, result.RegisteredRoleCount);
        Assert.Equal(_assignRolesToUserResult.InvalidRoleIds.Count, result.InvalidRoleIds.Count);
    }

    [Fact]
    public async Task RegisterRolesWithUser_Fails_WhenUserProcessorFails()
    {
        var request = _fixture.Create<RegisterRolesWithUserRequest>();
        _assignRolesToUserResult = _fixture.Create<AssignRolesToUserResult>() with
        {
            ResultCode = AssignRolesToUserResultCode.UserNotFoundError,
        };

        var result = await _registrationService.RegisterRolesWithUserAsync(request);

        Assert.Equal(AssignRolesToUserResultCode.UserNotFoundError, result.ResultCode);
        Assert.Equal(_assignRolesToUserResult.Message, result.Message);
        Assert.Equal(_assignRolesToUserResult.AddedRoleCount, result.RegisteredRoleCount);
        Assert.Equal(_assignRolesToUserResult.InvalidRoleIds.Count, result.InvalidRoleIds.Count);
    }

    [Fact]
    public async Task RegisterPermissionsWithRole_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() =>
            _registrationService.RegisterPermissionsWithRoleAsync(null!)
        );
        Assert.NotNull(ex);
        Assert.IsType<ArgumentNullException>(ex);
    }

    [Fact]
    public async Task RegisterPermissionsWithRole_Succeeds_WhenAllServicesSucceed()
    {
        var request = _fixture.Create<RegisterPermissionsWithRoleRequest>();
        _assignPermissionsToRoleResult = _fixture.Create<AssignPermissionsToRoleResult>() with
        {
            ResultCode = AssignPermissionsToRoleResultCode.Success,
        };

        var result = await _registrationService.RegisterPermissionsWithRoleAsync(request);

        Assert.Equal(AssignPermissionsToRoleResultCode.Success, result.ResultCode);
        Assert.Equal(_assignPermissionsToRoleResult.Message, result.Message);
        Assert.Equal(
            _assignPermissionsToRoleResult.AddedPermissionCount,
            result.RegisteredPermissionCount
        );
        Assert.Equal(
            _assignPermissionsToRoleResult.InvalidPermissionIds.Count,
            result.InvalidPermissionIds.Count
        );
    }

    [Fact]
    public async Task RegisterPermissionsWithRole_Fails_WhenRoleProcessorFails()
    {
        var request = _fixture.Create<RegisterPermissionsWithRoleRequest>();
        _assignPermissionsToRoleResult = _fixture.Create<AssignPermissionsToRoleResult>() with
        {
            ResultCode = AssignPermissionsToRoleResultCode.RoleNotFoundError,
        };

        var result = await _registrationService.RegisterPermissionsWithRoleAsync(request);

        Assert.Equal(AssignPermissionsToRoleResultCode.RoleNotFoundError, result.ResultCode);
        Assert.Equal(_assignPermissionsToRoleResult.Message, result.Message);
        Assert.Equal(
            _assignPermissionsToRoleResult.AddedPermissionCount,
            result.RegisteredPermissionCount
        );
        Assert.Equal(
            _assignPermissionsToRoleResult.InvalidPermissionIds.Count,
            result.InvalidPermissionIds.Count
        );
    }

    [Theory]
    [InlineData(CreateBasicAuthResultCode.Success, RegisterPasswordResultCode.Success)]
    [InlineData(
        CreateBasicAuthResultCode.BasicAuthExistsError,
        RegisterPasswordResultCode.BasicAuthExistsError
    )]
    [InlineData(
        CreateBasicAuthResultCode.PasswordValidationError,
        RegisterPasswordResultCode.PasswordValidationError
    )]
    public async Task RegisterPassword_ReturnsTheCreateResult_WhenTotpCheckPasses(
        Enum createResultCode,
        RegisterPasswordResultCode expected
    )
    {
        SetupTotpCheck(ReauthenticationResult.Succeeded);
        _createBasicAuthResultCode = (CreateBasicAuthResultCode)createResultCode;

        var result = await _registrationService.RegisterPasswordAsync(new("Password1!", "123456"));

        Assert.Equal(expected, result.ResultCode);
        _reauthenticationProviderMock.Verify(
            m =>
                m.VerifySecondFactorAsync(
                    It.IsAny<Guid>(),
                    It.Is<SecondFactorProof>(p => p.Code == "123456")
                ),
            Times.Once
        );
        _mockAuthenticationProvider.Verify(
            m => m.RevokeAllUserAuthTokensAsync(It.IsAny<Guid>(), It.IsAny<Guid?>()),
            expected == RegisterPasswordResultCode.Success ? Times.Once() : Times.Never()
        );
    }

    [Fact]
    public Task RegisterPassword_DoesNotCreate_WhenTotpCodeMissing() =>
        AssertRegisterPasswordRefusedByTotpCheck(
            ReauthenticationResultCode.SecondFactorRequiredError,
            RegisterPasswordResultCode.SecondFactorRequiredError
        );

    [Fact]
    public Task RegisterPassword_DoesNotCreate_WhenTotpCodeInvalid() =>
        AssertRegisterPasswordRefusedByTotpCheck(
            ReauthenticationResultCode.InvalidSecondFactorError,
            RegisterPasswordResultCode.InvalidSecondFactorError
        );

    private async Task AssertRegisterPasswordRefusedByTotpCheck(
        ReauthenticationResultCode totpResultCode,
        RegisterPasswordResultCode expected
    )
    {
        SetupTotpCheck(new(totpResultCode, "totp failed"));

        var result = await _registrationService.RegisterPasswordAsync(new("Password1!"));

        Assert.Equal(expected, result.ResultCode);
        Assert.Equal("totp failed", result.Message);
        _basicAuthProcessorMock.Verify(
            m => m.CreateBasicAuthAsync(It.IsAny<CreateBasicAuthRequest>()),
            Times.Never
        );
    }

    [Fact]
    public async Task RegisterPassword_Throws_WithNullRequest()
    {
        var ex = await Record.ExceptionAsync(() =>
            _registrationService.RegisterPasswordAsync(null!)
        );

        Assert.IsType<ArgumentNullException>(ex);
    }

    private void SetupTotpCheck(ReauthenticationResult result) =>
        _reauthenticationProviderMock
            .Setup(m => m.VerifySecondFactorAsync(It.IsAny<Guid>(), It.IsAny<SecondFactorProof>()))
            .ReturnsAsync(result);

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task RegisterPasskey_IssuesRecoveryCodes_OnlyForTheFirstSecondFactor(
        bool hadFactor,
        bool expectsCodes
    )
    {
        SetupTotpCheck(ReauthenticationResult.Succeeded);
        var before = hadFactor ? new SecondFactors(true, false, null) : SecondFactors.None;
        var request = new RegisterPasskeyRequest(Name: "Laptop", Attestation: null!);
        _secondFactorProviderMock
            .Setup(x => x.GetSecondFactorsAsync(It.IsAny<Guid>()))
            .ReturnsAsync(before);
        _secondFactorProviderMock
            .Setup(x => x.IssueRecoveryCodesIfFirstAsync(It.IsAny<Guid>(), before))
            .ReturnsAsync(expectsCodes ? ["ABCD-EFGH"] : null);
        _passkeyProcessorMock
            .Setup(x => x.RegisterPasskeyAsync(It.IsAny<Guid>(), request))
            .ReturnsAsync(
                new RegisterPasskeyResult(
                    RegisterPasskeyResultCode.Success,
                    "",
                    Guid.CreateVersion7(),
                    null
                )
            );

        var result = await _registrationService.RegisterPasskeyAsync(request);

        Assert.Equal(RegisterPasskeyResultCode.Success, result.ResultCode);
        Assert.Equal(expectsCodes, result.RecoveryCodes != null);
        _mockAuthenticationProvider.Verify(
            m => m.RevokeAllUserAuthTokensAsync(It.IsAny<Guid>(), It.IsAny<Guid?>()),
            Times.Once
        );
    }

    [Fact]
    public async Task RegisterPasskey_IssuesNoCodes_AndKeepsSessions_WhenItFails()
    {
        SetupTotpCheck(ReauthenticationResult.Succeeded);
        _secondFactorProviderMock
            .Setup(x => x.GetSecondFactorsAsync(It.IsAny<Guid>()))
            .ReturnsAsync(SecondFactors.None);
        _passkeyProcessorMock
            .Setup(x =>
                x.RegisterPasskeyAsync(It.IsAny<Guid>(), It.IsAny<RegisterPasskeyRequest>())
            )
            .ReturnsAsync(
                new RegisterPasskeyResult(
                    RegisterPasskeyResultCode.InvalidAttestationError,
                    "no",
                    Guid.Empty,
                    null
                )
            );

        var result = await _registrationService.RegisterPasskeyAsync(new(null!, "Laptop"));

        Assert.Equal(RegisterPasskeyResultCode.InvalidAttestationError, result.ResultCode);
        _secondFactorProviderMock.Verify(
            x => x.IssueRecoveryCodesIfFirstAsync(It.IsAny<Guid>(), It.IsAny<SecondFactors>()),
            Times.Never
        );
        _mockAuthenticationProvider.Verify(
            m => m.RevokeAllUserAuthTokensAsync(It.IsAny<Guid>(), It.IsAny<Guid?>()),
            Times.Never
        );
    }

    [Theory]
    [InlineData(
        ReauthenticationResultCode.SecondFactorRequiredError,
        StartPasskeyRegistrationResultCode.SecondFactorRequiredError
    )]
    [InlineData(
        ReauthenticationResultCode.InvalidSecondFactorError,
        StartPasskeyRegistrationResultCode.InvalidSecondFactorError
    )]
    public async Task StartPasskeyRegistration_IssuesNoChallenge_WithoutProofOfTheExistingFactor(
        Enum proofCode,
        StartPasskeyRegistrationResultCode expected
    )
    {
        SetupTotpCheck(new ReauthenticationResult((ReauthenticationResultCode)proofCode, "no"));

        var result = await _registrationService.StartPasskeyRegistrationAsync(
            new StartPasskeyRegistrationRequest("bad")
        );

        Assert.Equal(expected, result.ResultCode);
        Assert.Null(result.OptionsJson);
        _passkeyProcessorMock.Verify(
            x => x.StartPasskeyRegistrationAsync(It.IsAny<Guid>()),
            Times.Never
        );
    }

    [Fact]
    public async Task StartPasskeyRegistration_ChecksTheProofItWasGiven_ThenStarts()
    {
        SetupTotpCheck(ReauthenticationResult.Succeeded);
        var assertion = new PasskeyAssertion("cred", "data", "client", "sig", null);
        _passkeyProcessorMock
            .Setup(x => x.StartPasskeyRegistrationAsync(It.IsAny<Guid>()))
            .ReturnsAsync(
                new StartPasskeyRegistrationResult(
                    StartPasskeyRegistrationResultCode.Success,
                    string.Empty,
                    "{}"
                )
            );

        var result = await _registrationService.StartPasskeyRegistrationAsync(
            new StartPasskeyRegistrationRequest("123456", assertion)
        );

        Assert.Equal(StartPasskeyRegistrationResultCode.Success, result.ResultCode);
        _reauthenticationProviderMock.Verify(x =>
            x.VerifySecondFactorAsync(It.IsAny<Guid>(), new SecondFactorProof("123456", assertion))
        );
    }
}
