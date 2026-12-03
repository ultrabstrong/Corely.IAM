using Corely.IAM.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Roles.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.Roles.Processors;

internal class RoleProcessorAuthorizationDecorator(
    IRoleProcessor inner,
    IAuthorizationProvider authorizationProvider
) : IRoleProcessor
{
    public async Task<CreateRoleResult> CreateRoleAsync(CreateRoleRequest createRoleRequest) =>
        authorizationProvider.HasAccountContext(createRoleRequest.OwnerAccountId)
        && await authorizationProvider.IsAuthorizedAsync(AuthAction.Create, Role.RESOURCE_TYPE)
            ? await inner.CreateRoleAsync(createRoleRequest)
            : new CreateRoleResult(
                CreateRoleResultCode.UnauthorizedError,
                "Unauthorized to create role",
                Guid.Empty
            );

    public Task<CreateDefaultSystemRolesResult> CreateDefaultSystemRolesAsync(
        Guid ownerAccountId
    ) => inner.CreateDefaultSystemRolesAsync(ownerAccountId);

    public async Task<GetRoleResult> GetRoleAsync(Guid roleId) =>
        await authorizationProvider.IsAuthorizedAsync(AuthAction.Read, Role.RESOURCE_TYPE, roleId)
            ? await inner.GetRoleAsync(roleId)
            : new GetRoleResult(
                GetRoleResultCode.UnauthorizedError,
                $"Unauthorized to read role {roleId}",
                null
            );

    public async Task<GetRoleResult> GetRoleAsync(string roleName, Guid ownerAccountId) =>
        await authorizationProvider.IsAuthorizedAsync(AuthAction.Read, Role.RESOURCE_TYPE)
            ? await inner.GetRoleAsync(roleName, ownerAccountId)
            : new GetRoleResult(
                GetRoleResultCode.UnauthorizedError,
                $"Unauthorized to read role {roleName}",
                null
            );

    public async Task<ListResult<Role>> ListRolesAsync(
        ListRolesRequest request,
        IReadOnlySet<Guid>? authorizedResourceIds = null
    )
    {
        if (
            !authorizationProvider.HasAccountContext(request.AccountId)
            || !await authorizationProvider.IsAuthorizedAsync(AuthAction.Read, Role.RESOURCE_TYPE)
        )
        {
            return new ListResult<Role>(
                RetrieveResultCode.UnauthorizedError,
                "Unauthorized to list roles",
                null
            );
        }

        // Never the caller's scope: it could only widen it.
        return await inner.ListRolesAsync(
            request,
            await authorizationProvider.GetAuthorizedResourceIdsAsync(
                AuthAction.Read,
                Role.RESOURCE_TYPE
            )
        );
    }

    public async Task<GetResult<Role>> GetRoleByIdAsync(
        Guid roleId,
        bool hydrate,
        AccountScope accountId
    ) =>
        authorizationProvider.HasAccountContext(accountId.Id)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Read,
            Role.RESOURCE_TYPE,
            roleId
        )
            ? await inner.GetRoleByIdAsync(roleId, hydrate, accountId)
            : new GetResult<Role>(
                RetrieveResultCode.UnauthorizedError,
                $"Unauthorized to read role {roleId}",
                null
            );

    public async Task<AssignPermissionsToRoleResult> AssignPermissionsToRoleAsync(
        AssignPermissionsToRoleRequest request
    )
    {
        if (
            !authorizationProvider.HasAccountContext(request.AccountId.Id)
            || !await authorizationProvider.IsAuthorizedAsync(
                AuthAction.Update,
                Role.RESOURCE_TYPE,
                request.RoleId
            )
            || !await authorizationProvider.IsAuthorizedAsync(
                AuthAction.Read,
                Permission.RESOURCE_TYPE,
                [.. request.PermissionIds]
            )
        )
        {
            return new AssignPermissionsToRoleResult(
                AssignPermissionsToRoleResultCode.UnauthorizedError,
                $"Unauthorized to update role {request.RoleId} or read permissions",
                0,
                []
            );
        }

        if (!await authorizationProvider.CanGrantPermissionsAsync(request.PermissionIds))
        {
            return new AssignPermissionsToRoleResult(
                AssignPermissionsToRoleResultCode.UnauthorizedError,
                "Cannot grant permissions you do not hold",
                0,
                []
            );
        }

        return await inner.AssignPermissionsToRoleAsync(request);
    }

    public async Task<RemovePermissionsFromRoleResult> RemovePermissionsFromRoleAsync(
        RemovePermissionsFromRoleRequest request
    ) =>
        authorizationProvider.HasAccountContext(request.AccountId.Id)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Update,
            Role.RESOURCE_TYPE,
            request.RoleId
        )
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Read,
            Permission.RESOURCE_TYPE,
            [.. request.PermissionIds]
        )
            ? await inner.RemovePermissionsFromRoleAsync(request)
            : new RemovePermissionsFromRoleResult(
                RemovePermissionsFromRoleResultCode.UnauthorizedError,
                $"Unauthorized to update role {request.RoleId} or read permissions",
                0,
                []
            );

    public async Task<ModifyResult> UpdateRoleAsync(UpdateRoleRequest request) =>
        authorizationProvider.HasAccountContext(request.AccountId)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Update,
            Role.RESOURCE_TYPE,
            request.RoleId
        )
            ? await inner.UpdateRoleAsync(request)
            : new ModifyResult(
                ModifyResultCode.UnauthorizedError,
                $"Unauthorized to update role {request.RoleId}"
            );

    public async Task<DeleteRoleResult> DeleteRoleAsync(Guid roleId, AccountScope accountId) =>
        authorizationProvider.HasAccountContext(accountId.Id)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Delete,
            Role.RESOURCE_TYPE,
            roleId
        )
            ? await inner.DeleteRoleAsync(roleId, accountId)
            : new DeleteRoleResult(
                DeleteRoleResultCode.UnauthorizedError,
                $"Unauthorized to delete role {roleId}"
            );
}
