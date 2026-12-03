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

    public Task<RetrieveListResult<Permission>> ListPermissionsAsync(
        ListPermissionsRequest request
    ) =>
        auditProvider.RecordAsync(
            Read(Permission.RESOURCE_TYPE) with
            {
                AccountId = request.AccountId,
            },
            () => inner.ListPermissionsAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<Permission>> GetPermissionAsync(
        Guid permissionId,
        bool hydrate = false
    ) =>
        auditProvider.RecordAsync(
            Read(Permission.RESOURCE_TYPE) with
            {
                ResourceIds = [permissionId],
            },
            () => inner.GetPermissionAsync(permissionId, hydrate),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveListResult<Group>> ListGroupsAsync(ListGroupsRequest request) =>
        auditProvider.RecordAsync(
            Read(Group.RESOURCE_TYPE) with
            {
                AccountId = request.AccountId,
            },
            () => inner.ListGroupsAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<Group>> GetGroupAsync(Guid groupId, bool hydrate = false) =>
        auditProvider.RecordAsync(
            Read(Group.RESOURCE_TYPE) with
            {
                ResourceIds = [groupId],
            },
            () => inner.GetGroupAsync(groupId, hydrate),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveListResult<Role>> ListRolesAsync(ListRolesRequest request) =>
        auditProvider.RecordAsync(
            Read(Role.RESOURCE_TYPE) with
            {
                AccountId = request.AccountId,
            },
            () => inner.ListRolesAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<Role>> GetRoleAsync(Guid roleId, bool hydrate = false) =>
        auditProvider.RecordAsync(
            Read(Role.RESOURCE_TYPE) with
            {
                ResourceIds = [roleId],
            },
            () => inner.GetRoleAsync(roleId, hydrate),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveListResult<ApiKey>> ListApiKeysAsync(ListApiKeysRequest request) =>
        auditProvider.RecordAsync(
            Read(ApiKey.RESOURCE_TYPE) with
            {
                AccountId = request.AccountId,
            },
            () => inner.ListApiKeysAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<ApiKey>> GetApiKeyAsync(Guid apiKeyId, bool hydrate = false) =>
        auditProvider.RecordAsync(
            Read(ApiKey.RESOURCE_TYPE) with
            {
                ResourceIds = [apiKeyId],
            },
            () => inner.GetApiKeyAsync(apiKeyId, hydrate),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveListResult<User>> ListUsersAsync(ListUsersRequest request) =>
        auditProvider.RecordAsync(
            Read(User.RESOURCE_TYPE) with
            {
                AccountId = request.AccountId,
            },
            () => inner.ListUsersAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<User>> GetUserAsync(Guid userId, bool hydrate = false) =>
        auditProvider.RecordAsync(
            Read(User.RESOURCE_TYPE) with
            {
                ResourceIds = [userId],
            },
            () => inner.GetUserAsync(userId, hydrate),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveListResult<Account>> ListAccountsAsync(ListAccountsRequest request) =>
        auditProvider.RecordAsync(
            Read(Account.RESOURCE_TYPE) with
            {
                AccountId = Guid.Empty,
            },
            () => inner.ListAccountsAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<Account>> GetAccountAsync(
        Guid accountId,
        bool hydrate = false
    ) =>
        auditProvider.RecordAsync(
            InAccount(accountId),
            () => inner.GetAccountAsync(accountId, hydrate),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<
        RetrieveSingleResult<List<EffectivePermission>>
    > GetCurrentUserEffectivePermissionsAsync(string resourceType, Guid? resourceId = null) =>
        auditProvider.RecordAsync(
            Read(resourceType) with
            {
                ResourceIds = resourceId is { } id ? [id] : [],
            },
            () => inner.GetCurrentUserEffectivePermissionsAsync(resourceType, resourceId),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<
        RetrieveSingleResult<IIamSymmetricEncryptionProvider>
    > GetAccountSymmetricEncryptionProviderAsync(Guid accountId) =>
        auditProvider.RecordAsync(
            InAccount(accountId),
            () => inner.GetAccountSymmetricEncryptionProviderAsync(accountId),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<
        RetrieveSingleResult<IIamAsymmetricEncryptionProvider>
    > GetAccountAsymmetricEncryptionProviderAsync(Guid accountId) =>
        auditProvider.RecordAsync(
            InAccount(accountId),
            () => inner.GetAccountAsymmetricEncryptionProviderAsync(accountId),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<
        RetrieveSingleResult<IIamAsymmetricSignatureProvider>
    > GetAccountAsymmetricSignatureProviderAsync(Guid accountId) =>
        auditProvider.RecordAsync(
            InAccount(accountId),
            () => inner.GetAccountAsymmetricSignatureProviderAsync(accountId),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveSingleResult<AccountJsonWebKeySet>> GetAccountJsonWebKeySetAsync(
        Guid accountId
    ) =>
        auditProvider.RecordAsync(
            InAccount(accountId),
            () => inner.GetAccountJsonWebKeySetAsync(accountId),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RevealAccountKeyResult> RevealAccountKeyAsync(RevealAccountKeyRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Execute, Account.SECRET_KEYS_RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.AccountId],
            },
            () => inner.RevealAccountKeyAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<
        RetrieveSingleResult<IIamSymmetricEncryptionProvider>
    > GetUserSymmetricEncryptionProviderAsync() =>
        auditProvider.RecordAsync(
            OwnUser(),
            () => inner.GetUserSymmetricEncryptionProviderAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<
        RetrieveSingleResult<IIamAsymmetricEncryptionProvider>
    > GetUserAsymmetricEncryptionProviderAsync() =>
        auditProvider.RecordAsync(
            OwnUser(),
            () => inner.GetUserAsymmetricEncryptionProviderAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<
        RetrieveSingleResult<IIamAsymmetricSignatureProvider>
    > GetUserAsymmetricSignatureProviderAsync() =>
        auditProvider.RecordAsync(
            OwnUser(),
            () => inner.GetUserAsymmetricSignatureProviderAsync(),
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
        auditProvider.RecordAsync(
            OwnUser(),
            () => inner.ListPasskeysAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    private static AuditCall OwnUser() => Read(User.RESOURCE_TYPE) with { AccountId = Guid.Empty };
}
