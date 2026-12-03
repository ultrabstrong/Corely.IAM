using Corely.IAM.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Roles.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Entities;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Users.Processors;

internal class UserProcessorAuthorizationDecorator(
    IUserProcessor inner,
    IAuthorizationProvider authorizationProvider
) : IUserProcessor
{
    public Task<CreateUserResult> CreateUserAsync(CreateUserRequest request) =>
        inner.CreateUserAsync(request);

    public async Task<GetUserResult> GetUserAsync(Guid userId) =>
        await authorizationProvider.IsAuthorizedAsync(AuthAction.Read, User.RESOURCE_TYPE, userId)
            ? await inner.GetUserAsync(userId)
            : new GetUserResult(
                GetUserResultCode.UnauthorizedError,
                $"Unauthorized to read user {userId}",
                null
            );

    public async Task<ModifyResult> UpdateUserAsync(UpdateUserRequest request) =>
        authorizationProvider.IsAuthorizedForOwnUser(request.UserId)
            ? await inner.UpdateUserAsync(request)
            : new ModifyResult(
                ModifyResultCode.UnauthorizedError,
                $"Unauthorized to update user {request.UserId}"
            );

    public async Task<GetAsymmetricKeyResult> GetAsymmetricSignatureVerificationKeyAsync(
        Guid userId
    ) =>
        await authorizationProvider.IsAuthorizedAsync(AuthAction.Read, User.RESOURCE_TYPE, userId)
            ? await inner.GetAsymmetricSignatureVerificationKeyAsync(userId)
            : new GetAsymmetricKeyResult(
                GetAsymmetricKeyResultCode.UnauthorizedError,
                $"Unauthorized to read user {userId}",
                null
            );

    public async Task<GetResult<UserEntity>> GetCurrentUserKeysAsync() =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.GetCurrentUserKeysAsync()
            : new GetResult<UserEntity>(
                RetrieveResultCode.UnauthorizedError,
                "Unauthorized to get user keys",
                null
            );

    public async Task<AssignRolesToUserResult> AssignRolesToUserAsync(
        AssignRolesToUserRequest request
    )
    {
        if (
            !authorizationProvider.HasAccountContext(request.AccountId.Id)
            || !await authorizationProvider.IsAuthorizedAsync(
                AuthAction.Update,
                User.RESOURCE_TYPE,
                request.UserId
            )
            || !await authorizationProvider.IsAuthorizedAsync(
                AuthAction.Read,
                Role.RESOURCE_TYPE,
                [.. request.RoleIds]
            )
        )
        {
            return new AssignRolesToUserResult(
                AssignRolesToUserResultCode.UnauthorizedError,
                $"Unauthorized to update user {request.UserId} or read roles",
                0,
                []
            );
        }

        if (!await authorizationProvider.CanGrantRolesAsync(request.RoleIds))
        {
            return new AssignRolesToUserResult(
                AssignRolesToUserResultCode.UnauthorizedError,
                "Cannot grant permissions you do not hold",
                0,
                []
            );
        }

        return await inner.AssignRolesToUserAsync(request);
    }

    public Task<AssignRolesToUserResult> AssignOwnerRolesToUserAsync(
        Guid roleId,
        Guid userId,
        Guid accountId
    ) => inner.AssignOwnerRolesToUserAsync(roleId, userId, accountId);

    public async Task<RemoveRolesFromUserResult> RemoveRolesFromUserAsync(
        RemoveRolesFromUserRequest request
    ) =>
        authorizationProvider.HasAccountContext(request.AccountId.Id)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Update,
            User.RESOURCE_TYPE,
            request.UserId
        )
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Read,
            Role.RESOURCE_TYPE,
            [.. request.RoleIds]
        )
            ? await inner.RemoveRolesFromUserAsync(request)
            : new RemoveRolesFromUserResult(
                RemoveRolesFromUserResultCode.UnauthorizedError,
                $"Unauthorized to update user {request.UserId} or read roles",
                0,
                []
            );

    public async Task<DeleteUserResult> DeleteUserAsync(Guid userId) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await inner.DeleteUserAsync(userId)
            : new DeleteUserResult(
                DeleteUserResultCode.UnauthorizedError,
                $"Unauthorized to delete user {userId}"
            );

    public async Task<ListResult<User>> ListUsersAsync(
        ListUsersRequest request,
        IReadOnlySet<Guid>? authorizedResourceIds = null
    )
    {
        if (
            !authorizationProvider.HasAccountContext(request.AccountId)
            || !await authorizationProvider.IsAuthorizedAsync(AuthAction.Read, User.RESOURCE_TYPE)
        )
        {
            return new ListResult<User>(
                RetrieveResultCode.UnauthorizedError,
                "Unauthorized to list users",
                null
            );
        }

        // Never the caller's scope: it could only widen it.
        return await inner.ListUsersAsync(
            request,
            await authorizationProvider.GetAuthorizedResourceIdsAsync(
                AuthAction.Read,
                User.RESOURCE_TYPE
            )
        );
    }

    public async Task<GetResult<User>> GetUserByIdAsync(
        Guid userId,
        bool hydrate,
        AccountScope accountId
    ) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
        || (
            authorizationProvider.HasAccountContext(accountId.Id)
            && await authorizationProvider.IsAuthorizedAsync(
                AuthAction.Read,
                User.RESOURCE_TYPE,
                userId
            )
        )
            ? await inner.GetUserByIdAsync(userId, hydrate, accountId)
            : new GetResult<User>(
                RetrieveResultCode.UnauthorizedError,
                $"Unauthorized to read user {userId}",
                null
            );
}
