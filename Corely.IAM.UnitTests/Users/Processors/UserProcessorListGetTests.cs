using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Accounts.Entities;
using Corely.IAM.Accounts.Models;
using Corely.IAM.EmailVerifications.Entities;
using Corely.IAM.EmailVerifications.Processors;
using Corely.IAM.EmailVerifications.Providers;
using Corely.IAM.Groups.Entities;
using Corely.IAM.Models;
using Corely.IAM.Roles.Entities;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Entities;
using Corely.IAM.Users.Models;
using Corely.IAM.Users.Processors;
using Corely.IAM.Users.Providers;
using Corely.IAM.Validators;
using Corely.Security.Encryption.Factories;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.UnitTests.Users.Processors;

public class UserProcessorListGetTests
{
    private readonly ServiceFactory _serviceFactory = new();
    private readonly UserProcessor _userProcessor;
    private readonly Guid _accountId = Guid.CreateVersion7();

    public UserProcessorListGetTests()
    {
        var userContextSetter = _serviceFactory.GetRequiredService<IUserContextSetter>();
        var user = new User
        {
            Id = Guid.CreateVersion7(),
            Username = "testuser",
            Email = "test@test.com",
        };
        var account = new Account { Id = _accountId, AccountName = "TestAccount" };
        userContextSetter.SetUserContext(new UserContext(user, account, "device1", [account]));

        var reauthentication = new Mock<IReauthenticationProvider>();
        reauthentication
            .Setup(r => r.VerifyAccountKeyProofAsync(It.IsAny<Guid>(), It.IsAny<AccountKeyProof>()))
            .ReturnsAsync(ReauthenticationResult.Succeeded);
        _userProcessor = new UserProcessor(
            _serviceFactory.GetRequiredService<IRepo<UserEntity>>(),
            _serviceFactory.GetRequiredService<IReadonlyRepo<RoleEntity>>(),
            _serviceFactory.GetRequiredService<IUserOwnershipProcessor>(),
            _serviceFactory.GetRequiredService<ISecurityProvider>(),
            _serviceFactory.GetRequiredService<IValidationProvider>(),
            _serviceFactory.GetRequiredService<IUserContextProvider>(),
            _serviceFactory.GetRequiredService<IRepo<EmailVerificationEntity>>(),
            reauthentication.Object,
            _serviceFactory.GetRequiredService<IEmailVerificationProcessor>(),
            _serviceFactory.GetRequiredService<EmailVerificationRequirement>(),
            TimeProvider.System,
            _serviceFactory.GetRequiredService<ILogger<UserProcessor>>()
        );
    }

    private async Task<UserEntity> CreateUserEntityAsync(
        string username,
        Guid? accountId = null,
        List<AccountEntity>? accounts = null,
        List<GroupEntity>? groups = null,
        List<RoleEntity>? roles = null
    )
    {
        var userRepo = _serviceFactory.GetRequiredService<IRepo<UserEntity>>();
        var effectiveAccountId = accountId ?? _accountId;
        var user = new UserEntity
        {
            Id = Guid.CreateVersion7(),
            Username = username,
            Email = $"{username}@test.com",
            Accounts =
                accounts
                ?? [new AccountEntity { Id = effectiveAccountId, AccountName = "TestAccount" }],
            Groups = groups ?? [],
            Roles = roles ?? [],
        };
        return await userRepo.CreateAsync(user);
    }

    private async Task<AccountEntity> CreateAccountEntityAsync(string name, Guid? id = null)
    {
        var accountRepo = _serviceFactory.GetRequiredService<IRepo<AccountEntity>>();
        var account = new AccountEntity { Id = id ?? Guid.CreateVersion7(), AccountName = name };
        return await accountRepo.CreateAsync(account);
    }

    private async Task<GroupEntity> CreateGroupEntityAsync(string name)
    {
        var groupRepo = _serviceFactory.GetRequiredService<IRepo<GroupEntity>>();
        var group = new GroupEntity
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            AccountId = _accountId,
            Users = [],
            Roles = [],
        };
        return await groupRepo.CreateAsync(group);
    }

    private async Task<RoleEntity> CreateRoleEntityAsync(string name)
    {
        var roleRepo = _serviceFactory.GetRequiredService<IRepo<RoleEntity>>();
        var role = new RoleEntity
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            AccountId = _accountId,
            Account = new AccountEntity { Id = _accountId },
            Groups = [],
            Users = [],
            Permissions = [],
        };
        return await roleRepo.CreateAsync(role);
    }

    [Fact]
    public async Task ListUsers_ReturnsPagedResults()
    {
        await CreateUserEntityAsync("user1");
        await CreateUserEntityAsync("user2");
        await CreateUserEntityAsync("user3");

        var result = await _userProcessor.ListUsersAsync(new(_accountId, Take: 10));

        Assert.Equal(RetrieveResultCode.Success, result.ResultCode);
        Assert.NotNull(result.Data);
        Assert.Equal(3, result.Data.TotalCount);
        Assert.Equal(3, result.Data.Items.Count);
    }

    [Fact]
    public async Task ListUsers_ScopesToAccount()
    {
        var otherAccountId = Guid.CreateVersion7();
        await CreateUserEntityAsync("myuser");
        await CreateUserEntityAsync(
            "otheruser",
            accounts: [new AccountEntity { Id = otherAccountId, AccountName = "OtherAccount" }]
        );

        var result = await _userProcessor.ListUsersAsync(new(_accountId, Take: 10));

        Assert.Equal(RetrieveResultCode.Success, result.ResultCode);
        Assert.NotNull(result.Data);
        Assert.Equal(1, result.Data.TotalCount);
        Assert.Single(result.Data.Items);
        Assert.Equal("myuser", result.Data.Items[0].Username);
    }

    [Fact]
    public async Task ListUsers_AppliesPaging()
    {
        await CreateUserEntityAsync("user1");
        await CreateUserEntityAsync("user2");
        await CreateUserEntityAsync("user3");

        var result = await _userProcessor.ListUsersAsync(new(_accountId, Take: 2));

        Assert.Equal(RetrieveResultCode.Success, result.ResultCode);
        Assert.NotNull(result.Data);
        Assert.Equal(3, result.Data.TotalCount);
        Assert.Equal(2, result.Data.Items.Count);
        Assert.True(result.Data.HasMore);
    }

    [Fact]
    public async Task ListUsers_ReturnsEmptyWhenNoUsers()
    {
        var result = await _userProcessor.ListUsersAsync(new(_accountId, Take: 10));

        Assert.Equal(RetrieveResultCode.Success, result.ResultCode);
        Assert.NotNull(result.Data);
        Assert.Equal(0, result.Data.TotalCount);
        Assert.Empty(result.Data.Items);
    }

    [Fact]
    public async Task ListUsers_ReturnsLimitedFieldsOnly()
    {
        await CreateUserEntityAsync("limiteduser");

        var result = await _userProcessor.ListUsersAsync(new(_accountId, Take: 10));

        Assert.Equal(RetrieveResultCode.Success, result.ResultCode);
        var user = Assert.Single(result.Data!.Items);
        Assert.Equal("limiteduser", user.Username);
        Assert.Equal("limiteduser@test.com", user.Email);
        Assert.NotEqual(Guid.Empty, user.Id);

        Assert.Equal(0, user.TotalSuccessfulLogins);
        Assert.Null(user.LastSuccessfulLoginUtc);
        Assert.Equal(0, user.FailedLoginsSinceLastSuccess);
        Assert.Equal(0, user.TotalFailedLogins);
        Assert.Null(user.LastFailedLoginUtc);

        Assert.Null(user.SymmetricKeys);
        Assert.Null(user.AsymmetricKeys);
        Assert.Null(user.Accounts);
        Assert.Null(user.Groups);
        Assert.Null(user.Roles);
    }

    [Fact]
    public async Task GetUserById_ReturnsUserWhenFound()
    {
        var user = await CreateUserEntityAsync("testuser1");

        var result = await _userProcessor.GetUserByIdAsync(
            user.Id,
            hydrate: false,
            AccountScope.Any
        );

        Assert.Equal(RetrieveResultCode.Success, result.ResultCode);
        Assert.NotNull(result.Data);
        Assert.Equal(user.Id, result.Data.Id);
        Assert.Equal("testuser1", result.Data.Username);
        Assert.Null(result.Data.Accounts);
        Assert.Null(result.Data.Groups);
        Assert.Null(result.Data.Roles);
    }

    [Fact]
    public async Task GetUserById_ReturnsNotFoundWhenUserDoesNotExist()
    {
        var result = await _userProcessor.GetUserByIdAsync(
            Guid.CreateVersion7(),
            hydrate: false,
            AccountScope.Any
        );

        Assert.Equal(RetrieveResultCode.NotFoundError, result.ResultCode);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task GetUserById_HydratesAccountsGroupsAndRoles()
    {
        var group = await CreateGroupEntityAsync("TestGroup");
        var role = await CreateRoleEntityAsync("TestRole");
        var account = new AccountEntity { Id = _accountId, AccountName = "TestAccount" };
        var user = await CreateUserEntityAsync(
            "hydrateduser",
            accounts: [account],
            groups: [group],
            roles: [role]
        );

        var result = await _userProcessor.GetUserByIdAsync(
            user.Id,
            hydrate: true,
            AccountScope.Any
        );

        Assert.Equal(RetrieveResultCode.Success, result.ResultCode);
        Assert.NotNull(result.Data);
        Assert.Equal(user.Id, result.Data.Id);

        Assert.NotNull(result.Data.Accounts);
        Assert.Single(result.Data.Accounts);
        Assert.Equal(_accountId, result.Data.Accounts[0].Id);
        Assert.Equal("TestAccount", result.Data.Accounts[0].Name);

        Assert.NotNull(result.Data.Groups);
        Assert.Single(result.Data.Groups);
        Assert.Equal(group.Id, result.Data.Groups[0].Id);
        Assert.Equal("TestGroup", result.Data.Groups[0].Name);

        Assert.NotNull(result.Data.Roles);
        Assert.Single(result.Data.Roles);
        Assert.Equal(role.Id, result.Data.Roles[0].Id);
        Assert.Equal("TestRole", result.Data.Roles[0].Name);
    }

    [Fact]
    public async Task GetUserById_Hydrate_FiltersGroupsAndRolesToCurrentAccount()
    {
        var groupRepo = _serviceFactory.GetRequiredService<IRepo<GroupEntity>>();
        var roleRepo = _serviceFactory.GetRequiredService<IRepo<RoleEntity>>();

        var otherAccountId = Guid.CreateVersion7();
        var groupCurrentAccount = await CreateGroupEntityAsync("GroupCurrentAccount");
        var groupOtherAccount = await groupRepo.CreateAsync(
            new GroupEntity
            {
                Id = Guid.CreateVersion7(),
                Name = "GroupOtherAccount",
                AccountId = otherAccountId,
                Users = [],
                Roles = [],
            }
        );
        var roleCurrentAccount = await CreateRoleEntityAsync("RoleCurrentAccount");
        var roleOtherAccount = await roleRepo.CreateAsync(
            new RoleEntity
            {
                Id = Guid.CreateVersion7(),
                Name = "RoleOtherAccount",
                AccountId = otherAccountId,
                Groups = [],
                Users = [],
                Permissions = [],
            }
        );
        var user = await CreateUserEntityAsync(
            "crossaccountuser",
            groups: [groupCurrentAccount, groupOtherAccount],
            roles: [roleCurrentAccount, roleOtherAccount]
        );

        var result = await _userProcessor.GetUserByIdAsync(
            user.Id,
            hydrate: true,
            AccountScope.Any
        );

        Assert.Equal(RetrieveResultCode.Success, result.ResultCode);
        Assert.NotNull(result.Data);
        Assert.Single(result.Data.Groups!);
        Assert.Equal(groupCurrentAccount.Id, result.Data.Groups![0].Id);
        Assert.Single(result.Data.Roles!);
        Assert.Equal(roleCurrentAccount.Id, result.Data.Roles![0].Id);
    }

    [Fact]
    public async Task GetUserById_ReturnsEmptyChildrenWhenHydratedWithNoChildren()
    {
        var user = await CreateUserEntityAsync("emptyuser");

        var result = await _userProcessor.GetUserByIdAsync(
            user.Id,
            hydrate: true,
            AccountScope.Any
        );

        Assert.Equal(RetrieveResultCode.Success, result.ResultCode);
        Assert.NotNull(result.Data);
        Assert.NotNull(result.Data.Accounts);
        Assert.NotNull(result.Data.Groups);
        Assert.Empty(result.Data.Groups);
        Assert.NotNull(result.Data.Roles);
        Assert.Empty(result.Data.Roles);
    }

    [Fact]
    public async Task GetUserById_ReturnsNotFoundWhenUserBelongsToDifferentAccount()
    {
        var otherAccountId = Guid.CreateVersion7();
        var user = await CreateUserEntityAsync(
            "otheraccountuser",
            accounts: [new AccountEntity { Id = otherAccountId, AccountName = "OtherAccount" }]
        );

        var result = await _userProcessor.GetUserByIdAsync(
            user.Id,
            hydrate: false,
            accountId: _accountId
        );

        Assert.Equal(RetrieveResultCode.NotFoundError, result.ResultCode);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task GetUserById_ReturnsOwnUser_WhenUserHasNoAccount()
    {
        var user = await CreateUserEntityAsync("noaccountuser", accounts: []);
        SignInWithoutAccount(user);

        var result = await _userProcessor.GetUserByIdAsync(user.Id, hydrate: false, default);

        Assert.Equal(RetrieveResultCode.Success, result.ResultCode);
        Assert.Equal(user.Id, result.Data!.Id);
    }

    [Fact]
    public async Task GetUserById_ReturnsNotFoundForAnotherUser_WhenCallerHasNoAccount()
    {
        var caller = await CreateUserEntityAsync("noaccountcaller", accounts: []);
        var other = await CreateUserEntityAsync("noaccountother", accounts: []);
        SignInWithoutAccount(caller);

        var result = await _userProcessor.GetUserByIdAsync(other.Id, hydrate: false, default);

        Assert.Equal(RetrieveResultCode.NotFoundError, result.ResultCode);
        Assert.Null(result.Data);
    }

    private void SignInWithoutAccount(UserEntity user) =>
        _serviceFactory
            .GetRequiredService<IUserContextSetter>()
            .SetUserContext(
                new UserContext(
                    new User
                    {
                        Id = user.Id,
                        Username = user.Username,
                        Email = user.Email,
                    },
                    null,
                    "device1",
                    []
                )
            );
}
