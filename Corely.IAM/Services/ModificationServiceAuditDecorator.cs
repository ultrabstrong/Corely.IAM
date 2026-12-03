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

internal class ModificationServiceAuditDecorator(
    IModificationService inner,
    IAuditProvider auditProvider
) : IModificationService
{
    private const string SERVICE = nameof(IModificationService);

    public Task<ModifyResult> ModifyAccountAsync(UpdateAccountRequest request) =>
        auditProvider.RecordAsync(
            Update(Account.RESOURCE_TYPE, request.AccountId, request.AccountId),
            () => inner.ModifyAccountAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> ModifyUserAsync(UpdateUserRequest request) =>
        auditProvider.RecordAsync(
            Update(User.RESOURCE_TYPE, Guid.Empty, request.UserId),
            () => inner.ModifyUserAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> ModifyGroupAsync(UpdateGroupRequest request) =>
        auditProvider.RecordAsync(
            Update(Group.RESOURCE_TYPE, request.AccountId, request.GroupId),
            () => inner.ModifyGroupAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> ModifyRoleAsync(UpdateRoleRequest request) =>
        auditProvider.RecordAsync(
            Update(Role.RESOURCE_TYPE, request.AccountId, request.RoleId),
            () => inner.ModifyRoleAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> ModifyPermissionAsync(UpdatePermissionRequest request) =>
        auditProvider.RecordAsync(
            Update(Permission.RESOURCE_TYPE, request.AccountId, request.PermissionId),
            () => inner.ModifyPermissionAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> ModifyApiKeyAsync(UpdateApiKeyRequest request) =>
        auditProvider.RecordAsync(
            Update(ApiKey.RESOURCE_TYPE, request.AccountId, request.ApiKeyId),
            () => inner.ModifyApiKeyAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RotateApiKeySecretResult> RotateApiKeySecretAsync(
        RotateApiKeySecretRequest request
    ) =>
        auditProvider.RecordAsync(
            Update(ApiKey.RESOURCE_TYPE, request.AccountId, request.ApiKeyId),
            () => inner.RotateApiKeySecretAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> RotateAccountKeyAsync(RotateAccountKeyRequest request) =>
        auditProvider.RecordAsync(
            Update(Account.RESOURCE_TYPE, request.AccountId, request.AccountId),
            () => inner.RotateAccountKeyAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<CompromiseAccountKeyResult> RotateCompromisedAccountKeyAsync(
        RotateCompromisedAccountKeyRequest request
    ) =>
        auditProvider.RecordAsync(
            Update(Account.RESOURCE_TYPE, request.AccountId, request.AccountId),
            () => inner.RotateCompromisedAccountKeyAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<CompromiseAccountKeyResult> MarkAccountKeyCompromisedAsync(
        MarkAccountKeyCompromisedRequest request
    ) =>
        auditProvider.RecordAsync(
            Update(Account.RESOURCE_TYPE, request.AccountId, request.AccountId),
            () => inner.MarkAccountKeyCompromisedAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> RotateCurrentUserKeyAsync(KeyType keyType) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, User.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.RotateCurrentUserKeyAsync(keyType),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyPasswordResult> ModifyPasswordAsync(ModifyPasswordRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, User.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.ModifyPasswordAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> ModifyPasskeyAsync(UpdatePasskeyRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, User.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.ModifyPasskeyAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    private static AuditCall Update(string resourceType, Guid accountId, Guid resourceId) =>
        new(SERVICE, AuthAction.Update, resourceType)
        {
            AccountId = accountId,
            ResourceIds = [resourceId],
        };
}
