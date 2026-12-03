using Corely.IAM.Accounts.Models;
using Corely.IAM.ApiKeys.Models;
using Corely.IAM.Audits.Enums;
using Corely.IAM.Audits.Models;
using Corely.IAM.Audits.Providers;
using Corely.IAM.Groups.Models;
using Corely.IAM.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Roles.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Services;

internal class DeregistrationServiceAuditDecorator(
    IDeregistrationService inner,
    IAuditProvider auditProvider
) : IDeregistrationService
{
    private const string SERVICE = nameof(IDeregistrationService);

    public Task<DeregisterUserResult> DeregisterUserAsync() =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Delete, User.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
                Detail = AuditDetail.DeletedUsername,
            },
            () => inner.DeregisterUserAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeregisterAccountResult> DeregisterAccountAsync(DeregisterAccountRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Delete, Account.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.AccountId],
                Detail = AuditDetail.DeletedAccountName,
            },
            () => inner.DeregisterAccountAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeregisterAccountAccessResult> DeregisterAccountAccessAsync(
        DeregisterAccountAccessRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, Account.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.AccountId],
            },
            () => inner.DeregisterAccountAccessAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeregisterGroupResult> DeregisterGroupAsync(DeregisterGroupRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Delete, Group.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.GroupId],
            },
            () => inner.DeregisterGroupAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeregisterRoleResult> DeregisterRoleAsync(DeregisterRoleRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Delete, Role.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.RoleId],
            },
            () => inner.DeregisterRoleAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeregisterPermissionResult> DeregisterPermissionAsync(
        DeregisterPermissionRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Delete, Permission.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.PermissionId],
            },
            () => inner.DeregisterPermissionAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeregisterUserFromAccountResult> DeregisterUserFromAccountAsync(
        DeregisterUserFromAccountRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, Account.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.AccountId, request.UserId],
            },
            () => inner.DeregisterUserFromAccountAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeregisterUsersFromGroupResult> DeregisterUsersFromGroupAsync(
        DeregisterUsersFromGroupRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, Group.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.GroupId, .. request.UserIds ?? []],
            },
            () => inner.DeregisterUsersFromGroupAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeregisterRolesFromGroupResult> DeregisterRolesFromGroupAsync(
        DeregisterRolesFromGroupRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, Group.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.GroupId, .. request.RoleIds ?? []],
            },
            () => inner.DeregisterRolesFromGroupAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeregisterApiKeyResult> DeregisterApiKeyAsync(DeregisterApiKeyRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Delete, ApiKey.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.ApiKeyId],
            },
            () => inner.DeregisterApiKeyAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeregisterRolesFromApiKeyResult> DeregisterRolesFromApiKeyAsync(
        DeregisterRolesFromApiKeyRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, ApiKey.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.ApiKeyId, .. request.RoleIds ?? []],
            },
            () => inner.DeregisterRolesFromApiKeyAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeregisterApiKeysFromGroupResult> DeregisterApiKeysFromGroupAsync(
        DeregisterApiKeysFromGroupRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, Group.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.GroupId, .. request.ApiKeyIds ?? []],
            },
            () => inner.DeregisterApiKeysFromGroupAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeregisterRolesFromUserResult> DeregisterRolesFromUserAsync(
        DeregisterRolesFromUserRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, User.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.UserId, .. request.RoleIds ?? []],
            },
            () => inner.DeregisterRolesFromUserAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeregisterPermissionsFromRoleResult> DeregisterPermissionsFromRoleAsync(
        DeregisterPermissionsFromRoleRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, Role.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.RoleId, .. request.PermissionIds ?? []],
            },
            () => inner.DeregisterPermissionsFromRoleAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeregisterBasicAuthResult> DeregisterBasicAuthAsync(
        DeregisterBasicAuthRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Delete, User.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.DeregisterBasicAuthAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DeregisterPasskeyResult> DeregisterPasskeyAsync(DeregisterPasskeyRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Delete, User.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.DeregisterPasskeyAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );
}
