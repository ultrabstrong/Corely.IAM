using Corely.Common.Extensions;
using Corely.IAM.Accounts.Models;
using Corely.IAM.ApiKeys.Models;
using Corely.IAM.Audits.Models;
using Corely.IAM.Audits.Providers;
using Corely.IAM.Groups.Models;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Roles.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Services;

internal class RetrievalServiceAuditDecorator(IRetrievalService inner, IAuditProvider auditProvider)
    : IRetrievalService
{
    private const string SERVICE = nameof(IRetrievalService);

    private readonly IRetrievalService _inner = inner.ThrowIfNull(nameof(inner));
    private readonly IAuditProvider _auditProvider = auditProvider.ThrowIfNull(
        nameof(auditProvider)
    );

    public Task<RetrieveListResult<Permission>> ListPermissionsAsync(
        ListPermissionsRequest request
    ) =>
        _auditProvider.RecordAsync(
            Read(Permission.RESOURCE_TYPE) with
            {
                AccountId = request.AccountId,
            },
            () => _inner.ListPermissionsAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<Permission>> GetPermissionAsync(
        Guid permissionId,
        bool hydrate = false
    ) =>
        _auditProvider.RecordAsync(
            Read(Permission.RESOURCE_TYPE) with
            {
                ResourceIds = [permissionId],
            },
            () => _inner.GetPermissionAsync(permissionId, hydrate),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveListResult<Group>> ListGroupsAsync(ListGroupsRequest request) =>
        _auditProvider.RecordAsync(
            Read(Group.RESOURCE_TYPE) with
            {
                AccountId = request.AccountId,
            },
            () => _inner.ListGroupsAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<Group>> GetGroupAsync(Guid groupId, bool hydrate = false) =>
        _auditProvider.RecordAsync(
            Read(Group.RESOURCE_TYPE) with
            {
                ResourceIds = [groupId],
            },
            () => _inner.GetGroupAsync(groupId, hydrate),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveListResult<Role>> ListRolesAsync(ListRolesRequest request) =>
        _auditProvider.RecordAsync(
            Read(Role.RESOURCE_TYPE) with
            {
                AccountId = request.AccountId,
            },
            () => _inner.ListRolesAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<Role>> GetRoleAsync(Guid roleId, bool hydrate = false) =>
        _auditProvider.RecordAsync(
            Read(Role.RESOURCE_TYPE) with
            {
                ResourceIds = [roleId],
            },
            () => _inner.GetRoleAsync(roleId, hydrate),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveListResult<ApiKey>> ListApiKeysAsync(ListApiKeysRequest request) =>
        _auditProvider.RecordAsync(
            Read(ApiKey.RESOURCE_TYPE) with
            {
                AccountId = request.AccountId,
            },
            () => _inner.ListApiKeysAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<ApiKey>> GetApiKeyAsync(Guid apiKeyId, bool hydrate = false) =>
        _auditProvider.RecordAsync(
            Read(ApiKey.RESOURCE_TYPE) with
            {
                ResourceIds = [apiKeyId],
            },
            () => _inner.GetApiKeyAsync(apiKeyId, hydrate),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveListResult<User>> ListUsersAsync(ListUsersRequest request) =>
        _auditProvider.RecordAsync(
            Read(User.RESOURCE_TYPE) with
            {
                AccountId = request.AccountId,
            },
            () => _inner.ListUsersAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<User>> GetUserAsync(Guid userId, bool hydrate = false) =>
        _auditProvider.RecordAsync(
            Read(User.RESOURCE_TYPE) with
            {
                ResourceIds = [userId],
            },
            () => _inner.GetUserAsync(userId, hydrate),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveListResult<Account>> ListAccountsAsync(ListAccountsRequest request) =>
        _auditProvider.RecordAsync(
            Read(Account.RESOURCE_TYPE) with
            {
                AccountId = Guid.Empty,
            },
            () => _inner.ListAccountsAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<Account>> GetAccountAsync(
        Guid accountId,
        bool hydrate = false
    ) =>
        _auditProvider.RecordAsync(
            InAccount(accountId),
            () => _inner.GetAccountAsync(accountId, hydrate),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<
        RetrieveSingleResult<List<EffectivePermission>>
    > GetCurrentUserEffectivePermissionsAsync(string resourceType, Guid? resourceId = null) =>
        _auditProvider.RecordAsync(
            Read(resourceType) with
            {
                ResourceIds = resourceId is { } id ? [id] : [],
            },
            () => _inner.GetCurrentUserEffectivePermissionsAsync(resourceType, resourceId),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<
        RetrieveSingleResult<IIamSymmetricEncryptionProvider>
    > GetAccountSymmetricEncryptionProviderAsync(Guid accountId) =>
        _auditProvider.RecordAsync(
            InAccount(accountId),
            () => _inner.GetAccountSymmetricEncryptionProviderAsync(accountId),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<
        RetrieveSingleResult<IIamAsymmetricEncryptionProvider>
    > GetAccountAsymmetricEncryptionProviderAsync(Guid accountId) =>
        _auditProvider.RecordAsync(
            InAccount(accountId),
            () => _inner.GetAccountAsymmetricEncryptionProviderAsync(accountId),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<
        RetrieveSingleResult<IIamAsymmetricSignatureProvider>
    > GetAccountAsymmetricSignatureProviderAsync(Guid accountId) =>
        _auditProvider.RecordAsync(
            InAccount(accountId),
            () => _inner.GetAccountAsymmetricSignatureProviderAsync(accountId),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<AccountJsonWebKeySet>> GetAccountJsonWebKeySetAsync(
        Guid accountId
    ) =>
        _auditProvider.RecordAsync(
            InAccount(accountId),
            () => _inner.GetAccountJsonWebKeySetAsync(accountId),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RevealAccountKeyResult> RevealAccountKeyAsync(RevealAccountKeyRequest request) =>
        _auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Execute, Account.SECRET_KEYS_RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.AccountId],
            },
            () => _inner.RevealAccountKeyAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<
        RetrieveSingleResult<IIamSymmetricEncryptionProvider>
    > GetUserSymmetricEncryptionProviderAsync() =>
        _auditProvider.RecordAsync(
            OwnUser(),
            () => _inner.GetUserSymmetricEncryptionProviderAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<
        RetrieveSingleResult<IIamAsymmetricEncryptionProvider>
    > GetUserAsymmetricEncryptionProviderAsync() =>
        _auditProvider.RecordAsync(
            OwnUser(),
            () => _inner.GetUserAsymmetricEncryptionProviderAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<
        RetrieveSingleResult<IIamAsymmetricSignatureProvider>
    > GetUserAsymmetricSignatureProviderAsync() =>
        _auditProvider.RecordAsync(
            OwnUser(),
            () => _inner.GetUserAsymmetricSignatureProviderAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    private static AuditCall Read(string resourceType) =>
        new(SERVICE, AuthAction.Read, resourceType);

    private static AuditCall InAccount(Guid accountId) =>
        Read(Account.RESOURCE_TYPE) with
        {
            AccountId = accountId,
            ResourceIds = [accountId],
        };

    public Task<RetrieveSingleResult<List<Passkey>>> ListPasskeysAsync() =>
        _auditProvider.RecordAsync(
            OwnUser(),
            () => _inner.ListPasskeysAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    private static AuditCall OwnUser() => Read(User.RESOURCE_TYPE) with { AccountId = Guid.Empty };
}
