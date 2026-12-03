using Corely.IAM.ApiKeys.Models;
using Corely.IAM.Groups.Models;
using Corely.IAM.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Roles.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Groups.Processors;

internal class GroupProcessorAuthorizationDecorator(
    IGroupProcessor inner,
    IAuthorizationProvider authorizationProvider
) : IGroupProcessor
{
    public async Task<CreateGroupResult> CreateGroupAsync(CreateGroupRequest request) =>
        authorizationProvider.HasAccountContext(request.OwnerAccountId)
        && await authorizationProvider.IsAuthorizedAsync(AuthAction.Create, Group.RESOURCE_TYPE)
            ? await inner.CreateGroupAsync(request)
            : new CreateGroupResult(
                CreateGroupResultCode.UnauthorizedError,
                "Unauthorized to create group",
                Guid.Empty
            );

    public async Task<AddUsersToGroupResult> AddUsersToGroupAsync(AddUsersToGroupRequest request)
    {
        if (
            !authorizationProvider.HasAccountContext(request.AccountId.Id)
            || !await authorizationProvider.IsAuthorizedAsync(
                AuthAction.Update,
                Group.RESOURCE_TYPE,
                request.GroupId
            )
            || !await authorizationProvider.IsAuthorizedAsync(
                AuthAction.Read,
                User.RESOURCE_TYPE,
                [.. request.UserIds]
            )
        )
        {
            return new AddUsersToGroupResult(
                AddUsersToGroupResultCode.UnauthorizedError,
                $"Unauthorized to update group {request.GroupId} or read users",
                0,
                []
            );
        }

        if (!await authorizationProvider.CanGrantGroupAsync(request.GroupId))
        {
            return new AddUsersToGroupResult(
                AddUsersToGroupResultCode.UnauthorizedError,
                "Cannot grant permissions you do not hold",
                0,
                []
            );
        }

        return await inner.AddUsersToGroupAsync(request);
    }

    public async Task<RemoveUsersFromGroupResult> RemoveUsersFromGroupAsync(
        RemoveUsersFromGroupRequest request
    ) =>
        authorizationProvider.HasAccountContext(request.AccountId.Id)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Update,
            Group.RESOURCE_TYPE,
            request.GroupId
        )
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Read,
            User.RESOURCE_TYPE,
            [.. request.UserIds]
        )
            ? await inner.RemoveUsersFromGroupAsync(request)
            : new RemoveUsersFromGroupResult(
                RemoveUsersFromGroupResultCode.UnauthorizedError,
                $"Unauthorized to update group {request.GroupId} or read users",
                0,
                []
            );

    public async Task<AddApiKeysToGroupResult> AddApiKeysToGroupAsync(
        AddApiKeysToGroupRequest request
    )
    {
        if (
            !authorizationProvider.HasAccountContext(request.AccountId.Id)
            || !await authorizationProvider.IsAuthorizedAsync(
                AuthAction.Update,
                Group.RESOURCE_TYPE,
                request.GroupId
            )
            || !await authorizationProvider.IsAuthorizedAsync(
                AuthAction.Read,
                ApiKey.RESOURCE_TYPE,
                [.. request.ApiKeyIds]
            )
        )
        {
            return new AddApiKeysToGroupResult(
                AddApiKeysToGroupResultCode.UnauthorizedError,
                $"Unauthorized to update group {request.GroupId} or read API keys",
                0,
                []
            );
        }

        if (!await authorizationProvider.CanGrantGroupAsync(request.GroupId))
        {
            return new AddApiKeysToGroupResult(
                AddApiKeysToGroupResultCode.UnauthorizedError,
                "Cannot grant permissions you do not hold",
                0,
                []
            );
        }

        return await inner.AddApiKeysToGroupAsync(request);
    }

    public async Task<RemoveApiKeysFromGroupResult> RemoveApiKeysFromGroupAsync(
        RemoveApiKeysFromGroupRequest request
    ) =>
        authorizationProvider.HasAccountContext(request.AccountId.Id)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Update,
            Group.RESOURCE_TYPE,
            request.GroupId
        )
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Read,
            ApiKey.RESOURCE_TYPE,
            [.. request.ApiKeyIds]
        )
            ? await inner.RemoveApiKeysFromGroupAsync(request)
            : new RemoveApiKeysFromGroupResult(
                RemoveApiKeysFromGroupResultCode.UnauthorizedError,
                $"Unauthorized to update group {request.GroupId} or read API keys",
                0,
                []
            );

    public async Task<AssignRolesToGroupResult> AssignRolesToGroupAsync(
        AssignRolesToGroupRequest request
    )
    {
        if (
            !authorizationProvider.HasAccountContext(request.AccountId.Id)
            || !await authorizationProvider.IsAuthorizedAsync(
                AuthAction.Update,
                Group.RESOURCE_TYPE,
                request.GroupId
            )
            || !await authorizationProvider.IsAuthorizedAsync(
                AuthAction.Read,
                Role.RESOURCE_TYPE,
                [.. request.RoleIds]
            )
        )
        {
            return new AssignRolesToGroupResult(
                AssignRolesToGroupResultCode.UnauthorizedError,
                $"Unauthorized to update group {request.GroupId} or read roles",
                0,
                []
            );
        }

        if (!await authorizationProvider.CanGrantRolesAsync(request.RoleIds))
        {
            return new AssignRolesToGroupResult(
                AssignRolesToGroupResultCode.UnauthorizedError,
                "Cannot grant permissions you do not hold",
                0,
                []
            );
        }

        return await inner.AssignRolesToGroupAsync(request);
    }

    public async Task<RemoveRolesFromGroupResult> RemoveRolesFromGroupAsync(
        RemoveRolesFromGroupRequest request
    ) =>
        authorizationProvider.HasAccountContext(request.AccountId.Id)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Update,
            Group.RESOURCE_TYPE,
            request.GroupId
        )
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Read,
            Role.RESOURCE_TYPE,
            [.. request.RoleIds]
        )
            ? await inner.RemoveRolesFromGroupAsync(request)
            : new RemoveRolesFromGroupResult(
                RemoveRolesFromGroupResultCode.UnauthorizedError,
                $"Unauthorized to update group {request.GroupId} or read roles",
                0,
                []
            );

    public async Task<ModifyResult> UpdateGroupAsync(UpdateGroupRequest request) =>
        authorizationProvider.HasAccountContext(request.AccountId)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Update,
            Group.RESOURCE_TYPE,
            request.GroupId
        )
            ? await inner.UpdateGroupAsync(request)
            : new ModifyResult(
                ModifyResultCode.UnauthorizedError,
                $"Unauthorized to update group {request.GroupId}"
            );

    public async Task<DeleteGroupResult> DeleteGroupAsync(Guid groupId, AccountScope accountId) =>
        authorizationProvider.HasAccountContext(accountId.Id)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Delete,
            Group.RESOURCE_TYPE,
            groupId
        )
            ? await inner.DeleteGroupAsync(groupId, accountId)
            : new DeleteGroupResult(
                DeleteGroupResultCode.UnauthorizedError,
                $"Unauthorized to delete group {groupId}"
            );

    public async Task<ListResult<Group>> ListGroupsAsync(
        ListGroupsRequest request,
        IReadOnlySet<Guid>? authorizedResourceIds = null
    )
    {
        if (
            !authorizationProvider.HasAccountContext(request.AccountId)
            || !await authorizationProvider.IsAuthorizedAsync(AuthAction.Read, Group.RESOURCE_TYPE)
        )
        {
            return new ListResult<Group>(
                RetrieveResultCode.UnauthorizedError,
                "Unauthorized to list groups",
                null
            );
        }

        // Never the caller's scope: it could only widen it.
        return await inner.ListGroupsAsync(
            request,
            await authorizationProvider.GetAuthorizedResourceIdsAsync(
                AuthAction.Read,
                Group.RESOURCE_TYPE
            )
        );
    }

    public async Task<GetResult<Group>> GetGroupByIdAsync(
        Guid groupId,
        bool hydrate,
        AccountScope accountId
    ) =>
        authorizationProvider.HasAccountContext(accountId.Id)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Read,
            Group.RESOURCE_TYPE,
            groupId
        )
            ? await inner.GetGroupByIdAsync(groupId, hydrate, accountId)
            : new GetResult<Group>(
                RetrieveResultCode.UnauthorizedError,
                $"Unauthorized to read group {groupId}",
                null
            );
}
