using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Roles.Entities;
using Corely.IAM.Roles.Models;
using Corely.IAM.Users.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Users.Processors;

internal class UserOwnershipProcessor(
    IReadonlyRepo<RoleEntity> roleRepo,
    ILogger<UserOwnershipProcessor> logger
) : IUserOwnershipProcessor
{
    public async Task<IsSoleOwnerOfAccountResult> IsSoleOwnerOfAccountAsync(
        Guid userId,
        Guid accountId
    )
    {
        var hasDirectOwnership = await roleRepo.AnyAsync(r =>
            r.AccountId == accountId
            && r.Name == Role.OWNER_ROLE_NAME
            && r.IsSystemDefined
            && r.Users!.Any(u => u.Id == userId)
        );

        var hasGroupOwnership = await roleRepo.AnyAsync(r =>
            r.AccountId == accountId
            && r.Name == Role.OWNER_ROLE_NAME
            && r.IsSystemDefined
            && r.Groups!.Any(g => g.Users!.Any(u => u.Id == userId))
        );

        var userHasOwnerRole = hasDirectOwnership || hasGroupOwnership;

        if (!userHasOwnerRole)
        {
            logger.LogTrace(
                "User {UserId} does not have owner role for account {AccountId}",
                userId,
                accountId
            );
            return new IsSoleOwnerOfAccountResult(
                IsSoleOwner: false,
                UserHasOwnerRole: false,
                HasSingleOwnershipSource: true
            );
        }

        var hasSingleOwnershipSource = !(hasDirectOwnership && hasGroupOwnership);

        var otherOwnerExists = await roleRepo.AnyAsync(r =>
            r.AccountId == accountId
            && r.Name == Role.OWNER_ROLE_NAME
            && r.IsSystemDefined
            && (
                r.Users!.Any(u => u.Id != userId && u.Accounts!.Any(a => a.Id == accountId))
                || r.Groups!.Any(g =>
                    g.Users!.Any(u => u.Id != userId && u.Accounts!.Any(a => a.Id == accountId))
                )
            )
        );

        if (otherOwnerExists)
        {
            logger.LogTrace(
                "User {UserId} is not sole owner of account {AccountId} - other owners exist",
                userId,
                accountId
            );
            return new IsSoleOwnerOfAccountResult(
                IsSoleOwner: false,
                UserHasOwnerRole: true,
                HasSingleOwnershipSource: hasSingleOwnershipSource
            );
        }

        logger.LogInformation(
            "User {UserId} is the sole owner of account {AccountId}. HasOwnershipAssignedDirectly: {HasOwnershipAssignedDirectly}, HasOwnershipAssignedByGroup: {HasOwnershipAssignedByGroup}",
            userId,
            accountId,
            hasDirectOwnership,
            hasGroupOwnership
        );

        return new IsSoleOwnerOfAccountResult(
            IsSoleOwner: true,
            UserHasOwnerRole: true,
            HasSingleOwnershipSource: hasSingleOwnershipSource
        );
    }

    public async Task<bool> HasOwnershipOutsideGroupAsync(
        Guid userId,
        Guid accountId,
        Guid excludeGroupId
    )
    {
        var hasDirectOwnership = await roleRepo.AnyAsync(r =>
            r.AccountId == accountId
            && r.Name == Role.OWNER_ROLE_NAME
            && r.IsSystemDefined
            && r.Users!.Any(u => u.Id == userId)
        );

        if (hasDirectOwnership)
        {
            logger.LogTrace(
                "User {UserId} has direct owner role assignment for account {AccountId}",
                userId,
                accountId
            );
            return true;
        }

        var hasOwnershipViaOtherGroup = await roleRepo.AnyAsync(r =>
            r.AccountId == accountId
            && r.Name == Role.OWNER_ROLE_NAME
            && r.IsSystemDefined
            && r.Groups!.Any(g => g.Id != excludeGroupId && g.Users!.Any(u => u.Id == userId))
        );

        if (hasOwnershipViaOtherGroup)
        {
            logger.LogTrace(
                "User {UserId} has owner role via another group for account {AccountId} (excluding group {ExcludeGroupId})",
                userId,
                accountId,
                excludeGroupId
            );
            return true;
        }

        logger.LogTrace(
            "User {UserId} has no owner role outside of group {ExcludeGroupId} for account {AccountId}",
            userId,
            excludeGroupId,
            accountId
        );
        return false;
    }

    public async Task<bool> AnyUserHasOwnershipOutsideGroupAsync(
        IEnumerable<Guid> userIds,
        Guid accountId,
        Guid excludeGroupId
    )
    {
        foreach (var userId in userIds)
        {
            if (await HasOwnershipOutsideGroupAsync(userId, accountId, excludeGroupId))
            {
                return true;
            }
        }

        logger.LogTrace(
            "No users in {@UserIds} have owner role outside of group {ExcludeGroupId} for account {AccountId}",
            userIds,
            excludeGroupId,
            accountId
        );
        return false;
    }
}
