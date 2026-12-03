using Corely.IAM.Extensions;
using Corely.IAM.Groups.Models;
using Corely.IAM.Models;
using Corely.IAM.Security.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Groups.Processors;

internal class GroupProcessorTelemetryDecorator(
    IGroupProcessor inner,
    ILogger<GroupProcessorTelemetryDecorator> logger
) : IGroupProcessor
{
    public async Task<CreateGroupResult> CreateGroupAsync(CreateGroupRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(GroupProcessor),
            request,
            () => inner.CreateGroupAsync(request),
            logResult: true
        );

    public async Task<AddUsersToGroupResult> AddUsersToGroupAsync(AddUsersToGroupRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(GroupProcessor),
            request,
            () => inner.AddUsersToGroupAsync(request),
            logResult: true
        );

    public async Task<RemoveUsersFromGroupResult> RemoveUsersFromGroupAsync(
        RemoveUsersFromGroupRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(GroupProcessor),
            request,
            () => inner.RemoveUsersFromGroupAsync(request),
            logResult: true
        );

    public async Task<AddApiKeysToGroupResult> AddApiKeysToGroupAsync(
        AddApiKeysToGroupRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(GroupProcessor),
            request,
            () => inner.AddApiKeysToGroupAsync(request),
            logResult: true
        );

    public async Task<RemoveApiKeysFromGroupResult> RemoveApiKeysFromGroupAsync(
        RemoveApiKeysFromGroupRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(GroupProcessor),
            request,
            () => inner.RemoveApiKeysFromGroupAsync(request),
            logResult: true
        );

    public async Task<AssignRolesToGroupResult> AssignRolesToGroupAsync(
        AssignRolesToGroupRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(GroupProcessor),
            request,
            () => inner.AssignRolesToGroupAsync(request),
            logResult: true
        );

    public async Task<RemoveRolesFromGroupResult> RemoveRolesFromGroupAsync(
        RemoveRolesFromGroupRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(GroupProcessor),
            request,
            () => inner.RemoveRolesFromGroupAsync(request),
            logResult: true
        );

    public async Task<ModifyResult> UpdateGroupAsync(UpdateGroupRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(GroupProcessor),
            request,
            () => inner.UpdateGroupAsync(request),
            logResult: true
        );

    public async Task<DeleteGroupResult> DeleteGroupAsync(Guid groupId, AccountScope accountId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(GroupProcessor),
            new { groupId, accountId },
            () => inner.DeleteGroupAsync(groupId, accountId),
            logResult: true
        );

    public async Task<ListResult<Group>> ListGroupsAsync(
        ListGroupsRequest request,
        IReadOnlySet<Guid>? authorizedResourceIds = null
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(GroupProcessor),
            request,
            () => inner.ListGroupsAsync(request, authorizedResourceIds),
            logResult: true
        );

    public async Task<GetResult<Group>> GetGroupByIdAsync(
        Guid groupId,
        bool hydrate,
        AccountScope accountId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(GroupProcessor),
            new
            {
                groupId,
                hydrate,
                accountId,
            },
            () => inner.GetGroupByIdAsync(groupId, hydrate, accountId),
            logResult: true
        );
}
