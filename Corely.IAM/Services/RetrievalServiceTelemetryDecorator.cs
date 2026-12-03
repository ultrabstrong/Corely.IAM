using Corely.IAM.Accounts.Models;
using Corely.IAM.ApiKeys.Models;
using Corely.IAM.Extensions;
using Corely.IAM.Groups.Models;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Roles.Models;
using Corely.IAM.Security.Models;
using Corely.IAM.Users.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Services;

internal class RetrievalServiceTelemetryDecorator(
    IRetrievalService inner,
    ILogger<RetrievalServiceTelemetryDecorator> logger
) : IRetrievalService
{
    public async Task<RetrieveListResult<Permission>> ListPermissionsAsync(
        ListPermissionsRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            request,
            () => inner.ListPermissionsAsync(request),
            logResult: true
        );

    public async Task<RetrieveSingleResult<Permission>> GetPermissionAsync(
        Guid permissionId,
        bool hydrate = false
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { permissionId, hydrate },
            () => inner.GetPermissionAsync(permissionId, hydrate),
            logResult: true
        );

    public async Task<RetrieveListResult<Group>> ListGroupsAsync(ListGroupsRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            request,
            () => inner.ListGroupsAsync(request),
            logResult: true
        );

    public async Task<RetrieveSingleResult<Group>> GetGroupAsync(
        Guid groupId,
        bool hydrate = false
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { groupId, hydrate },
            () => inner.GetGroupAsync(groupId, hydrate),
            logResult: true
        );

    public async Task<RetrieveListResult<Role>> ListRolesAsync(ListRolesRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            request,
            () => inner.ListRolesAsync(request),
            logResult: true
        );

    public async Task<RetrieveSingleResult<Role>> GetRoleAsync(Guid roleId, bool hydrate = false) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { roleId, hydrate },
            () => inner.GetRoleAsync(roleId, hydrate),
            logResult: true
        );

    public async Task<RetrieveListResult<ApiKey>> ListApiKeysAsync(ListApiKeysRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            request,
            () => inner.ListApiKeysAsync(request),
            logResult: true
        );

    public async Task<RetrieveSingleResult<ApiKey>> GetApiKeyAsync(
        Guid apiKeyId,
        bool hydrate = false
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { apiKeyId, hydrate },
            () => inner.GetApiKeyAsync(apiKeyId, hydrate),
            logResult: true
        );

    public async Task<RetrieveListResult<User>> ListUsersAsync(ListUsersRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            request,
            () => inner.ListUsersAsync(request),
            logResult: true
        );

    public async Task<RetrieveSingleResult<User>> GetUserAsync(Guid userId, bool hydrate = false) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { userId, hydrate },
            () => inner.GetUserAsync(userId, hydrate),
            logResult: true
        );

    public async Task<RetrieveListResult<Account>> ListAccountsAsync(ListAccountsRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            request,
            () => inner.ListAccountsAsync(request),
            logResult: true
        );

    public async Task<RetrieveSingleResult<Account>> GetAccountAsync(
        Guid accountId,
        bool hydrate = false
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { accountId, hydrate },
            () => inner.GetAccountAsync(accountId, hydrate),
            logResult: true
        );

    public async Task<
        RetrieveSingleResult<List<EffectivePermission>>
    > GetCurrentUserEffectivePermissionsAsync(string resourceType, Guid? resourceId = null) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { resourceType, resourceId },
            () => inner.GetCurrentUserEffectivePermissionsAsync(resourceType, resourceId),
            logResult: true
        );

    public async Task<
        RetrieveSingleResult<IIamSymmetricEncryptionProvider>
    > GetAccountSymmetricEncryptionProviderAsync(Guid accountId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { accountId },
            () => inner.GetAccountSymmetricEncryptionProviderAsync(accountId),
            logResult: true
        );

    public async Task<
        RetrieveSingleResult<IIamAsymmetricEncryptionProvider>
    > GetAccountAsymmetricEncryptionProviderAsync(Guid accountId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { accountId },
            () => inner.GetAccountAsymmetricEncryptionProviderAsync(accountId),
            logResult: true
        );

    public async Task<
        RetrieveSingleResult<IIamAsymmetricSignatureProvider>
    > GetAccountAsymmetricSignatureProviderAsync(Guid accountId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { accountId },
            () => inner.GetAccountAsymmetricSignatureProviderAsync(accountId),
            logResult: true
        );

    public async Task<RetrieveSingleResult<AccountJsonWebKeySet>> GetAccountJsonWebKeySetAsync(
        Guid accountId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { accountId },
            () => inner.GetAccountJsonWebKeySetAsync(accountId)
        );

    public async Task<RevealAccountKeyResult> RevealAccountKeyAsync(
        RevealAccountKeyRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { request.AccountId, request.KeyType },
            () => inner.RevealAccountKeyAsync(request)
        );

    public async Task<
        RetrieveSingleResult<IIamSymmetricEncryptionProvider>
    > GetUserSymmetricEncryptionProviderAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { },
            () => inner.GetUserSymmetricEncryptionProviderAsync(),
            logResult: true
        );

    public async Task<
        RetrieveSingleResult<IIamAsymmetricEncryptionProvider>
    > GetUserAsymmetricEncryptionProviderAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { },
            () => inner.GetUserAsymmetricEncryptionProviderAsync(),
            logResult: true
        );

    public async Task<
        RetrieveSingleResult<IIamAsymmetricSignatureProvider>
    > GetUserAsymmetricSignatureProviderAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { },
            () => inner.GetUserAsymmetricSignatureProviderAsync(),
            logResult: true
        );

    public async Task<RetrieveSingleResult<List<Passkey>>> ListPasskeysAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { },
            () => inner.ListPasskeysAsync(),
            logResult: true
        );
}
