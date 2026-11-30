using Corely.Common.Extensions;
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
    private readonly IRetrievalService _inner = inner.ThrowIfNull(nameof(inner));
    private readonly ILogger<RetrievalServiceTelemetryDecorator> _logger = logger.ThrowIfNull(
        nameof(logger)
    );

    public async Task<RetrieveListResult<Permission>> ListPermissionsAsync(
        ListPermissionsRequest request
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            request,
            () => _inner.ListPermissionsAsync(request),
            logResult: true
        );

    public async Task<RetrieveSingleResult<Permission>> GetPermissionAsync(
        Guid permissionId,
        bool hydrate = false
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { permissionId, hydrate },
            () => _inner.GetPermissionAsync(permissionId, hydrate),
            logResult: true
        );

    public async Task<RetrieveListResult<Group>> ListGroupsAsync(ListGroupsRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            request,
            () => _inner.ListGroupsAsync(request),
            logResult: true
        );

    public async Task<RetrieveSingleResult<Group>> GetGroupAsync(
        Guid groupId,
        bool hydrate = false
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { groupId, hydrate },
            () => _inner.GetGroupAsync(groupId, hydrate),
            logResult: true
        );

    public async Task<RetrieveListResult<Role>> ListRolesAsync(ListRolesRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            request,
            () => _inner.ListRolesAsync(request),
            logResult: true
        );

    public async Task<RetrieveSingleResult<Role>> GetRoleAsync(Guid roleId, bool hydrate = false) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { roleId, hydrate },
            () => _inner.GetRoleAsync(roleId, hydrate),
            logResult: true
        );

    public async Task<RetrieveListResult<ApiKey>> ListApiKeysAsync(ListApiKeysRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            request,
            () => _inner.ListApiKeysAsync(request),
            logResult: true
        );

    public async Task<RetrieveSingleResult<ApiKey>> GetApiKeyAsync(
        Guid apiKeyId,
        bool hydrate = false
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { apiKeyId, hydrate },
            () => _inner.GetApiKeyAsync(apiKeyId, hydrate),
            logResult: true
        );

    public async Task<RetrieveListResult<User>> ListUsersAsync(ListUsersRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            request,
            () => _inner.ListUsersAsync(request),
            logResult: true
        );

    public async Task<RetrieveSingleResult<User>> GetUserAsync(Guid userId, bool hydrate = false) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { userId, hydrate },
            () => _inner.GetUserAsync(userId, hydrate),
            logResult: true
        );

    public async Task<RetrieveListResult<Account>> ListAccountsAsync(ListAccountsRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            request,
            () => _inner.ListAccountsAsync(request),
            logResult: true
        );

    public async Task<RetrieveSingleResult<Account>> GetAccountAsync(
        Guid accountId,
        bool hydrate = false
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { accountId, hydrate },
            () => _inner.GetAccountAsync(accountId, hydrate),
            logResult: true
        );

    public async Task<
        RetrieveSingleResult<List<EffectivePermission>>
    > GetCurrentUserEffectivePermissionsAsync(string resourceType, Guid? resourceId = null) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { resourceType, resourceId },
            () => _inner.GetCurrentUserEffectivePermissionsAsync(resourceType, resourceId),
            logResult: true
        );

    public async Task<
        RetrieveSingleResult<IIamSymmetricEncryptionProvider>
    > GetAccountSymmetricEncryptionProviderAsync(Guid accountId) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { accountId },
            () => _inner.GetAccountSymmetricEncryptionProviderAsync(accountId),
            logResult: true
        );

    public async Task<
        RetrieveSingleResult<IIamAsymmetricEncryptionProvider>
    > GetAccountAsymmetricEncryptionProviderAsync(Guid accountId) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { accountId },
            () => _inner.GetAccountAsymmetricEncryptionProviderAsync(accountId),
            logResult: true
        );

    public async Task<
        RetrieveSingleResult<IIamAsymmetricSignatureProvider>
    > GetAccountAsymmetricSignatureProviderAsync(Guid accountId) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { accountId },
            () => _inner.GetAccountAsymmetricSignatureProviderAsync(accountId),
            logResult: true
        );

    public async Task<RetrieveSingleResult<AccountJsonWebKeySet>> GetAccountJsonWebKeySetAsync(
        Guid accountId
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { accountId },
            () => _inner.GetAccountJsonWebKeySetAsync(accountId)
        );

    public async Task<RevealAccountKeyResult> RevealAccountKeyAsync(
        RevealAccountKeyRequest request
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { request.AccountId, request.KeyType },
            () => _inner.RevealAccountKeyAsync(request)
        );

    public async Task<
        RetrieveSingleResult<IIamSymmetricEncryptionProvider>
    > GetUserSymmetricEncryptionProviderAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { },
            () => _inner.GetUserSymmetricEncryptionProviderAsync(),
            logResult: true
        );

    public async Task<
        RetrieveSingleResult<IIamAsymmetricEncryptionProvider>
    > GetUserAsymmetricEncryptionProviderAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { },
            () => _inner.GetUserAsymmetricEncryptionProviderAsync(),
            logResult: true
        );

    public async Task<
        RetrieveSingleResult<IIamAsymmetricSignatureProvider>
    > GetUserAsymmetricSignatureProviderAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { },
            () => _inner.GetUserAsymmetricSignatureProviderAsync(),
            logResult: true
        );

    public async Task<RetrieveSingleResult<List<Passkey>>> ListPasskeysAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(RetrievalService),
            new { },
            () => _inner.ListPasskeysAsync(),
            logResult: true
        );
}
