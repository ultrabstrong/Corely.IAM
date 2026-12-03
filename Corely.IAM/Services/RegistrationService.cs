using Corely.Common.Filtering;
using Corely.Common.Filtering.Ordering;
using Corely.DataAccess.Interfaces.UnitOfWork;
using Corely.IAM.Accounts.Models;
using Corely.IAM.Accounts.Models.Extensions;
using Corely.IAM.Accounts.Processors;
using Corely.IAM.ApiKeys.Models;
using Corely.IAM.ApiKeys.Processors;
using Corely.IAM.BasicAuths.Models;
using Corely.IAM.BasicAuths.Models.Extensions;
using Corely.IAM.BasicAuths.Processors;
using Corely.IAM.EmailVerifications.Processors;
using Corely.IAM.Extensions;
using Corely.IAM.Groups.Models;
using Corely.IAM.Groups.Processors;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Processors;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Permissions.Processors;
using Corely.IAM.Roles.Models;
using Corely.IAM.Roles.Processors;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Models.Extensions;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Models;
using Corely.IAM.Users.Processors;
using Corely.IAM.Users.Providers;
using Corely.IAM.Validators;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Services;

internal class RegistrationService(
    ILogger<RegistrationService> logger,
    IAccountProcessor accountProcessor,
    IUserProcessor userProcessor,
    IBasicAuthProcessor basicAuthProcessor,
    IGroupProcessor groupProcessor,
    IRoleProcessor roleProcessor,
    IPermissionProcessor permissionProcessor,
    IApiKeyProcessor apiKeyProcessor,
    IUserContextProvider userContextProvider,
    IReauthenticationProvider reauthenticationProvider,
    IUnitOfWorkProvider uowProvider,
    IAuthenticationProvider authenticationProvider,
    IEmailVerificationProcessor emailVerificationProcessor,
    TimeProvider timeProvider,
    IPasskeyProcessor passkeyProcessor,
    ISecondFactorProvider secondFactorProvider
) : IRegistrationService
{
    public async Task<RegisterUserResult> RegisterUserAsync(RegisterUserRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        logger.LogInformation("Registering user {User}", request.Username);

        if (request.EmailVerified && userContextProvider.GetUserContext()?.IsSystemContext != true)
        {
            return new RegisterUserResult(
                RegisterUserResultCode.UnauthorizedError,
                "Only the system can register a user whose email is already confirmed",
                Guid.Empty
            );
        }

        var uowSucceeded = false;
        try
        {
            await uowProvider.BeginAsync();

            await emailVerificationProcessor.ReplaceUnconfirmedHolderAsync(request.Email);

            var userResult = await userProcessor.CreateUserAsync(
                new(
                    request.Username,
                    request.Email,
                    request.EmailVerified ? timeProvider.GetUtcNow().UtcDateTime : null
                )
            );
            if (userResult.ResultCode != CreateUserResultCode.Success)
            {
                logger.LogInformation(
                    "Registering user failed for username {Username}",
                    request.Username
                );
                return new RegisterUserResult(
                    RegisterUserResultCode.UserCreationError,
                    userResult.Message,
                    Guid.Empty
                );
            }

            var basicAuthResult = await basicAuthProcessor.CreateBasicAuthAsync(
                new(userResult.CreatedId, request.Password)
            );
            if (basicAuthResult.ResultCode != CreateBasicAuthResultCode.Success)
            {
                logger.LogInformation(
                    "Registering basic auth failed for username {Username}",
                    request.Username
                );
                return new RegisterUserResult(
                    RegisterUserResultCode.BasicAuthCreationError,
                    basicAuthResult.Message,
                    Guid.Empty
                );
            }

            await uowProvider.CommitAsync();
            uowSucceeded = true;
            logger.LogInformation(
                "User {Username} registered with Id {UserId}",
                request.Username,
                userResult.CreatedId
            );
            return new RegisterUserResult(
                RegisterUserResultCode.Success,
                string.Empty,
                userResult.CreatedId
            );
        }
        finally
        {
            if (!uowSucceeded)
            {
                await uowProvider.RollbackAsync();
            }
        }
    }

    public async Task<RegisterAccountResult> RegisterAccountAsync(RegisterAccountRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        logger.LogInformation("Registering account {AccountName}", request.AccountName);

        if (await emailVerificationProcessor.MustConfirmEmailAsync(request.OwnerUserId))
        {
            return new RegisterAccountResult(
                RegisterAccountResultCode.EmailNotVerifiedError,
                "The owner must confirm their email before creating an account",
                Guid.Empty
            );
        }

        var uowSucceeded = false;
        try
        {
            await uowProvider.BeginAsync();

            var ownerUserId = request.OwnerUserId;
            var createAccountResult = await accountProcessor.CreateAccountAsync(
                new(request.AccountName, ownerUserId)
            );
            if (createAccountResult.ResultCode != CreateAccountResultCode.Success)
            {
                logger.LogInformation(
                    "Registering account failed for account name {AccountName}",
                    request.AccountName
                );
                return new RegisterAccountResult(
                    createAccountResult.ResultCode switch
                    {
                        CreateAccountResultCode.UnauthorizedError =>
                            RegisterAccountResultCode.UnauthorizedError,
                        CreateAccountResultCode.AccountExistsError =>
                            RegisterAccountResultCode.AccountExistsError,
                        _ => RegisterAccountResultCode.AccountCreationError,
                    },
                    createAccountResult.Message,
                    Guid.Empty
                );
            }

            var rolesResult = await roleProcessor.CreateDefaultSystemRolesAsync(
                createAccountResult.CreatedId
            );
            await permissionProcessor.CreateDefaultSystemPermissionsAsync(
                createAccountResult.CreatedId
            );

            var assignRoleResult = await userProcessor.AssignOwnerRolesToUserAsync(
                rolesResult.OwnerRoleId,
                ownerUserId,
                createAccountResult.CreatedId
            );
            if (assignRoleResult.ResultCode != AssignRolesToUserResultCode.Success)
            {
                logger.LogInformation(
                    "Assigning owner role to user failed for account name {AccountName}",
                    request.AccountName
                );
                return new RegisterAccountResult(
                    RegisterAccountResultCode.SystemRoleAssignmentError,
                    assignRoleResult.Message,
                    Guid.Empty
                );
            }

            await uowProvider.CommitAsync();
            uowSucceeded = true;

            var context = userContextProvider.GetUserContext()!;
            if (!context.IsSystemContext)
            {
                context.AvailableAccounts.Add(
                    new Account
                    {
                        Id = createAccountResult.CreatedId,
                        AccountName = request.AccountName,
                    }
                );
            }

            logger.LogInformation(
                "Account {AccountName} registered with Id {AccountId}",
                request.AccountName,
                createAccountResult.CreatedId
            );
            return new RegisterAccountResult(
                RegisterAccountResultCode.Success,
                string.Empty,
                createAccountResult.CreatedId
            );
        }
        finally
        {
            if (!uowSucceeded)
            {
                await uowProvider.RollbackAsync();
            }
        }
    }

    public async Task<RegisterGroupResult> RegisterGroupAsync(RegisterGroupRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        logger.LogInformation("Registering group {GroupName}", request.GroupName);

        var result = await groupProcessor.CreateGroupAsync(
            new(request.GroupName, request.AccountId)
        );
        if (result.ResultCode != CreateGroupResultCode.Success)
        {
            logger.LogInformation(
                "Registering group failed for group name {GroupName}",
                request.GroupName
            );
            return new RegisterGroupResult(result.ResultCode, result.Message, Guid.Empty);
        }

        logger.LogInformation(
            "Group {GroupName} registered with Id {GroupId}",
            request.GroupName,
            result.CreatedId
        );

        return new RegisterGroupResult(result.ResultCode, string.Empty, result.CreatedId);
    }

    public async Task<RegisterRoleResult> RegisterRoleAsync(RegisterRoleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        logger.LogInformation("Registering role {RoleName}", request.RoleName);

        var result = await roleProcessor.CreateRoleAsync(new(request.RoleName, request.AccountId));
        if (result.ResultCode != CreateRoleResultCode.Success)
        {
            logger.LogInformation(
                "Registering role failed for role name {RoleName}",
                request.RoleName
            );
            return new RegisterRoleResult(result.ResultCode, result.Message, Guid.Empty);
        }

        logger.LogInformation(
            "Role {RoleName} registered with Id {RoleId}",
            request.RoleName,
            result.CreatedId
        );

        return new RegisterRoleResult(result.ResultCode, string.Empty, result.CreatedId);
    }

    public async Task<RegisterPermissionResult> RegisterPermissionAsync(
        RegisterPermissionRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        logger.LogInformation(
            "Registering permission for {ResourceType} - {ResourceId}",
            request.ResourceType,
            request.ResourceId
        );

        var result = await permissionProcessor.CreatePermissionAsync(
            new(
                request.AccountId,
                request.ResourceType,
                request.ResourceId,
                request.Create,
                request.Read,
                request.Update,
                request.Delete,
                request.Execute,
                request.Description
            )
        );
        if (result.ResultCode != CreatePermissionResultCode.Success)
        {
            logger.LogInformation(
                "Registering permission failed for {ResourceType} - {ResourceId}",
                request.ResourceType,
                request.ResourceId
            );
            return new RegisterPermissionResult(result.ResultCode, result.Message, Guid.Empty);
        }

        logger.LogInformation(
            "Permission for {ResourceType} - {ResourceId} registered with Id {PermissionId}",
            request.ResourceType,
            request.ResourceId,
            result.CreatedId
        );
        return new RegisterPermissionResult(result.ResultCode, string.Empty, result.CreatedId);
    }

    public async Task<RegisterUserWithAccountResult> RegisterUserWithAccountAsync(
        RegisterUserWithAccountRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        var accountId = request.AccountId;
        logger.LogInformation(
            "Registering user {UserId} with account {AccountId}",
            request.UserId,
            accountId
        );

        if (await emailVerificationProcessor.MustConfirmEmailAsync(request.UserId))
        {
            return new RegisterUserWithAccountResult(
                RegisterUserWithAccountResultCode.EmailNotVerifiedError,
                "The user must confirm their email before joining an account"
            );
        }

        var result = await accountProcessor.AddUserToAccountAsync(new(request.UserId, accountId));

        if (result.ResultCode != AddUserToAccountResultCode.Success)
        {
            logger.LogInformation(
                "Registering user {UserId} with account {AccountId} failed",
                request.UserId,
                accountId
            );
            return new RegisterUserWithAccountResult(
                result.ResultCode.ToRegisterUserWithAccountResultCode(),
                result.Message
            );
        }

        logger.LogInformation(
            "User {UserId} registered with account {AccountId}",
            request.UserId,
            accountId
        );
        return new RegisterUserWithAccountResult(
            RegisterUserWithAccountResultCode.Success,
            string.Empty
        );
    }

    public async Task<RegisterUsersWithGroupResult> RegisterUsersWithGroupAsync(
        RegisterUsersWithGroupRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        logger.LogInformation(
            "Registering user ids {@UserIds} with group id {GroupId}",
            request.UserIds,
            request.GroupId
        );

        var result = await groupProcessor.AddUsersToGroupAsync(
            new(request.UserIds, request.GroupId, request.AccountId)
        );
        if (
            result.ResultCode != AddUsersToGroupResultCode.Success
            && result.ResultCode != AddUsersToGroupResultCode.PartialSuccess
        )
        {
            logger.LogInformation(
                "Registering users with group failed for group id {GroupId}",
                request.GroupId
            );
            return new RegisterUsersWithGroupResult(
                result.ResultCode,
                result.Message ?? string.Empty,
                result.AddedUserCount,
                result.InvalidUserIds
            );
        }

        using (
            logger.BeginScope(
                new Dictionary<string, object> { ["@InvalidUserIds"] = result.InvalidUserIds }
            )
        )
        {
            logger.LogInformation(
                "Registered {RegisteredUserCount} users with group id {GroupId}",
                result.AddedUserCount,
                request.GroupId
            );
        }

        return new RegisterUsersWithGroupResult(
            result.ResultCode,
            result.Message ?? string.Empty,
            result.AddedUserCount,
            result.InvalidUserIds
        );
    }

    public async Task<RegisterRolesWithGroupResult> RegisterRolesWithGroupAsync(
        RegisterRolesWithGroupRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        logger.LogInformation(
            "Registering role ids {@RoleIds} with group id {GroupId}",
            request.RoleIds,
            request.GroupId
        );

        var result = await groupProcessor.AssignRolesToGroupAsync(
            new(request.RoleIds, request.GroupId, request.AccountId)
        );
        if (
            result.ResultCode != AssignRolesToGroupResultCode.Success
            && result.ResultCode != AssignRolesToGroupResultCode.PartialSuccess
        )
        {
            logger.LogInformation(
                "Registering roles with group failed for group id {GroupId}",
                request.GroupId
            );
            return new RegisterRolesWithGroupResult(
                result.ResultCode,
                result.Message ?? string.Empty,
                result.AddedRoleCount,
                result.InvalidRoleIds
            );
        }

        using (
            logger.BeginScope(
                new Dictionary<string, object> { ["@InvalidRoleIds"] = result.InvalidRoleIds }
            )
        )
        {
            logger.LogInformation(
                "Registered {RegisteredRoleCount} roles with group id {GroupId}",
                result.AddedRoleCount,
                request.GroupId
            );
        }

        return new RegisterRolesWithGroupResult(
            result.ResultCode,
            result.Message ?? string.Empty,
            result.AddedRoleCount,
            result.InvalidRoleIds
        );
    }

    public async Task<RegisterRolesWithUserResult> RegisterRolesWithUserAsync(
        RegisterRolesWithUserRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        logger.LogInformation(
            "Registering role ids {@RoleIds} with user id {UserId}",
            request.RoleIds,
            request.UserId
        );

        var result = await userProcessor.AssignRolesToUserAsync(
            new(request.RoleIds, request.UserId, request.AccountId)
        );
        if (
            result.ResultCode != AssignRolesToUserResultCode.Success
            && result.ResultCode != AssignRolesToUserResultCode.PartialSuccess
        )
        {
            logger.LogInformation(
                "Registering roles with user failed for user id {UserId}",
                request.UserId
            );
            return new RegisterRolesWithUserResult(
                result.ResultCode,
                result.Message ?? string.Empty,
                result.AddedRoleCount,
                result.InvalidRoleIds
            );
        }

        using (
            logger.BeginScope(
                new Dictionary<string, object> { ["@InvalidRoleIds"] = result.InvalidRoleIds }
            )
        )
        {
            logger.LogInformation(
                "Registered {RegisteredRoleCount} roles with user id {UserId}",
                result.AddedRoleCount,
                request.UserId
            );
        }

        return new RegisterRolesWithUserResult(
            result.ResultCode,
            result.Message ?? string.Empty,
            result.AddedRoleCount,
            result.InvalidRoleIds
        );
    }

    public async Task<RegisterApiKeyResult> RegisterApiKeyAsync(RegisterApiKeyRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        logger.LogInformation("Registering API key {ApiKeyName}", request.Name);

        var result = await apiKeyProcessor.CreateApiKeyAsync(
            new(request.Name, request.AccountId, request.Description, request.ExpiresUtc)
        );
        if (result.ResultCode != CreateApiKeyResultCode.Success)
        {
            logger.LogInformation(
                "Registering API key failed for API key name {ApiKeyName}",
                request.Name
            );
            return new RegisterApiKeyResult(result.ResultCode, result.Message, Guid.Empty, null);
        }

        logger.LogInformation(
            "API key {ApiKeyName} registered with Id {ApiKeyId}",
            request.Name,
            result.CreatedId
        );
        return new RegisterApiKeyResult(
            result.ResultCode,
            string.Empty,
            result.CreatedId,
            result.Key
        );
    }

    public async Task<RegisterRolesWithApiKeyResult> RegisterRolesWithApiKeyAsync(
        RegisterRolesWithApiKeyRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        logger.LogInformation(
            "Registering role ids {@RoleIds} with API key id {ApiKeyId}",
            request.RoleIds,
            request.ApiKeyId
        );

        var result = await apiKeyProcessor.AssignRolesToApiKeyAsync(
            new(request.RoleIds, request.ApiKeyId, request.AccountId)
        );

        logger.LogInformation(
            "Registered {RegisteredRoleCount} roles with API key id {ApiKeyId}",
            result.AddedRoleCount,
            request.ApiKeyId
        );
        return new RegisterRolesWithApiKeyResult(
            result.ResultCode,
            result.Message,
            result.AddedRoleCount,
            result.InvalidRoleIds
        );
    }

    public async Task<RegisterApiKeysWithGroupResult> RegisterApiKeysWithGroupAsync(
        RegisterApiKeysWithGroupRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        logger.LogInformation(
            "Registering API key ids {@ApiKeyIds} with group id {GroupId}",
            request.ApiKeyIds,
            request.GroupId
        );

        var result = await groupProcessor.AddApiKeysToGroupAsync(
            new(request.ApiKeyIds, request.GroupId, request.AccountId)
        );

        logger.LogInformation(
            "Registered {RegisteredApiKeyCount} API keys with group id {GroupId}",
            result.AddedApiKeyCount,
            request.GroupId
        );
        return new RegisterApiKeysWithGroupResult(
            result.ResultCode,
            result.Message,
            result.AddedApiKeyCount,
            result.InvalidApiKeyIds
        );
    }

    public async Task<RegisterPermissionsWithRoleResult> RegisterPermissionsWithRoleAsync(
        RegisterPermissionsWithRoleRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        logger.LogInformation(
            "Registering permission ids {@PermissionIds} with role id {RoleId}",
            request.PermissionIds,
            request.RoleId
        );

        var result = await roleProcessor.AssignPermissionsToRoleAsync(
            new(request.PermissionIds, request.RoleId, request.AccountId)
        );
        if (
            result.ResultCode != AssignPermissionsToRoleResultCode.Success
            && result.ResultCode != AssignPermissionsToRoleResultCode.PartialSuccess
        )
        {
            logger.LogInformation(
                "Registering permissions with role failed for role id {RoleId}",
                request.RoleId
            );
            return new RegisterPermissionsWithRoleResult(
                result.ResultCode,
                result.Message ?? string.Empty,
                result.AddedPermissionCount,
                result.InvalidPermissionIds
            );
        }

        using (
            logger.BeginScope(
                new Dictionary<string, object>
                {
                    ["@InvalidPermissionIds"] = result.InvalidPermissionIds,
                }
            )
        )
        {
            logger.LogInformation(
                "Registered {RegisteredPermissionCount} permissions with role id {RoleId}",
                result.AddedPermissionCount,
                request.RoleId
            );
        }

        return new RegisterPermissionsWithRoleResult(
            result.ResultCode,
            result.Message ?? string.Empty,
            result.AddedPermissionCount,
            result.InvalidPermissionIds
        );
    }

    public async Task<RegisterPasswordResult> RegisterPasswordAsync(RegisterPasswordRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        var context = userContextProvider.GetUserContext()!;
        var userId = context.User!.Id;
        logger.LogInformation("Registering password for user {UserId}", userId);

        var secondFactorResult = await reauthenticationProvider.VerifySecondFactorAsync(
            userId,
            request.SecondFactor
        );
        if (secondFactorResult.ResultCode != ReauthenticationResultCode.Success)
        {
            return new RegisterPasswordResult(
                secondFactorResult.ResultCode.ToRegisterPasswordResultCode(),
                secondFactorResult.Message
            );
        }

        var createResult = await basicAuthProcessor.CreateBasicAuthAsync(
            new(userId, request.Password)
        );
        if (createResult.ResultCode == CreateBasicAuthResultCode.Success)
            await authenticationProvider.RevokeAllUserAuthTokensAsync(userId, context.AuthTokenId);
        return new RegisterPasswordResult(
            createResult.ResultCode.ToRegisterPasswordResultCode(),
            createResult.Message
        );
    }

    public async Task<StartPasskeyRegistrationResult> StartPasskeyRegistrationAsync(
        StartPasskeyRegistrationRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        var userId = userContextProvider.GetUserContext()!.User!.Id;

        var proof = await reauthenticationProvider.VerifySecondFactorAsync(
            userId,
            request.SecondFactor
        );
        if (proof.ResultCode != ReauthenticationResultCode.Success)
        {
            return new StartPasskeyRegistrationResult(
                proof.ResultCode.ToStartPasskeyRegistrationResultCode(),
                proof.Message,
                null
            );
        }

        return await passkeyProcessor.StartPasskeyRegistrationAsync(userId);
    }

    public async Task<RegisterPasskeyResult> RegisterPasskeyAsync(RegisterPasskeyRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        var context = userContextProvider.GetUserContext()!;
        var userId = context.User!.Id;
        logger.LogInformation("Registering passkey for user {UserId}", userId);

        var before = await secondFactorProvider.GetSecondFactorsAsync(userId);
        var result = await passkeyProcessor.RegisterPasskeyAsync(userId, request);
        if (result.ResultCode != RegisterPasskeyResultCode.Success)
            return result;

        var recoveryCodes = await secondFactorProvider.IssueRecoveryCodesIfFirstAsync(
            userId,
            before
        );
        await authenticationProvider.RevokeAllUserAuthTokensAsync(userId, context.AuthTokenId);
        return result with { RecoveryCodes = recoveryCodes };
    }
}
