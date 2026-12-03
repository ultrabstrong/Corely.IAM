using Corely.IAM.Accounts.Models;
using Corely.IAM.ApiKeys.Models;
using Corely.IAM.Audits.Models;
using Corely.IAM.Audits.Providers;
using Corely.IAM.Groups.Models;
using Corely.IAM.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Roles.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Services;

internal class RegistrationServiceAuditDecorator(
    IRegistrationService inner,
    IAuditProvider auditProvider
) : IRegistrationService
{
    private const string SERVICE = nameof(IRegistrationService);

    public Task<RegisterUserResult> RegisterUserAsync(RegisterUserRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Create, User.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.RegisterUserAsync(request),
            r =>
                AuditOutcome.Of(r.ResultCode, r.CreatedUserId) with
                {
                    ActorUserId = r.CreatedUserId,
                }
        );

    public Task<RegisterAccountResult> RegisterAccountAsync(RegisterAccountRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Create, Account.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.RegisterAccountAsync(request),
            r =>
                AuditOutcome.Of(r.ResultCode, r.CreatedAccountId) with
                {
                    AccountId = r.CreatedAccountId,
                }
        );

    public Task<RegisterGroupResult> RegisterGroupAsync(RegisterGroupRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Create, Group.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
            },
            () => inner.RegisterGroupAsync(request),
            r => AuditOutcome.Of(r.ResultCode, r.CreatedGroupId)
        );

    public Task<RegisterRoleResult> RegisterRoleAsync(RegisterRoleRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Create, Role.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
            },
            () => inner.RegisterRoleAsync(request),
            r => AuditOutcome.Of(r.ResultCode, r.CreatedRoleId)
        );

    public Task<RegisterPermissionResult> RegisterPermissionAsync(
        RegisterPermissionRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Create, Permission.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
            },
            () => inner.RegisterPermissionAsync(request),
            r => AuditOutcome.Of(r.ResultCode, r.CreatedPermissionId)
        );

    public Task<RegisterUserWithAccountResult> RegisterUserWithAccountAsync(
        RegisterUserWithAccountRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, Account.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.AccountId, request.UserId],
            },
            () => inner.RegisterUserWithAccountAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RegisterUsersWithGroupResult> RegisterUsersWithGroupAsync(
        RegisterUsersWithGroupRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, Group.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.GroupId, .. request.UserIds ?? []],
            },
            () => inner.RegisterUsersWithGroupAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RegisterRolesWithGroupResult> RegisterRolesWithGroupAsync(
        RegisterRolesWithGroupRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, Group.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.GroupId, .. request.RoleIds ?? []],
            },
            () => inner.RegisterRolesWithGroupAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RegisterApiKeyResult> RegisterApiKeyAsync(RegisterApiKeyRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Create, ApiKey.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
            },
            () => inner.RegisterApiKeyAsync(request),
            r => AuditOutcome.Of(r.ResultCode, r.CreatedApiKeyId)
        );

    public Task<RegisterRolesWithApiKeyResult> RegisterRolesWithApiKeyAsync(
        RegisterRolesWithApiKeyRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, ApiKey.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.ApiKeyId, .. request.RoleIds ?? []],
            },
            () => inner.RegisterRolesWithApiKeyAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RegisterApiKeysWithGroupResult> RegisterApiKeysWithGroupAsync(
        RegisterApiKeysWithGroupRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, Group.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.GroupId, .. request.ApiKeyIds ?? []],
            },
            () => inner.RegisterApiKeysWithGroupAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RegisterRolesWithUserResult> RegisterRolesWithUserAsync(
        RegisterRolesWithUserRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, User.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.UserId, .. request.RoleIds ?? []],
            },
            () => inner.RegisterRolesWithUserAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RegisterPermissionsWithRoleResult> RegisterPermissionsWithRoleAsync(
        RegisterPermissionsWithRoleRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, Role.RESOURCE_TYPE)
            {
                AccountId = request.AccountId,
                ResourceIds = [request.RoleId, .. request.PermissionIds ?? []],
            },
            () => inner.RegisterPermissionsWithRoleAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RegisterPasswordResult> RegisterPasswordAsync(RegisterPasswordRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Create, User.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.RegisterPasswordAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<StartPasskeyRegistrationResult> StartPasskeyRegistrationAsync(
        StartPasskeyRegistrationRequest request
    ) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Create, User.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.StartPasskeyRegistrationAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RegisterPasskeyResult> RegisterPasskeyAsync(RegisterPasskeyRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Create, User.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.RegisterPasskeyAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );
}
