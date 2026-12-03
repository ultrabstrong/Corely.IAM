using Corely.IAM.Models;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.Services;

internal class DeregistrationServiceAuthorizationDecorator(
    IDeregistrationService inner,
    IAuthorizationProvider authorizationProvider
) : IDeregistrationService
{
    public Task<DeregisterUserResult> DeregisterUserAsync() =>
        authorizationProvider.IsNonSystemUserContext()
            ? inner.DeregisterUserAsync()
            : Task.FromResult(
                new DeregisterUserResult(
                    DeregisterUserResultCode.UnauthorizedError,
                    "Unauthorized to delete user"
                )
            );

    public async Task<DeregisterAccountResult> DeregisterAccountAsync(
        DeregisterAccountRequest request
    ) => await inner.DeregisterAccountAsync(request);

    public Task<DeregisterAccountAccessResult> DeregisterAccountAccessAsync(
        DeregisterAccountAccessRequest request
    ) => inner.DeregisterAccountAccessAsync(request);

    public Task<DeregisterGroupResult> DeregisterGroupAsync(DeregisterGroupRequest request) =>
        inner.DeregisterGroupAsync(request);

    public Task<DeregisterRoleResult> DeregisterRoleAsync(DeregisterRoleRequest request) =>
        inner.DeregisterRoleAsync(request);

    public Task<DeregisterPermissionResult> DeregisterPermissionAsync(
        DeregisterPermissionRequest request
    ) => inner.DeregisterPermissionAsync(request);

    public async Task<DeregisterUserFromAccountResult> DeregisterUserFromAccountAsync(
        DeregisterUserFromAccountRequest request
    ) =>
        authorizationProvider.HasAccountContext(request.AccountId)
        || authorizationProvider.IsAuthorizedForOwnUser(request.UserId)
            ? await inner.DeregisterUserFromAccountAsync(request)
            : new DeregisterUserFromAccountResult(
                DeregisterUserFromAccountResultCode.UnauthorizedError,
                "Unauthorized to remove user from account"
            );

    public Task<DeregisterUsersFromGroupResult> DeregisterUsersFromGroupAsync(
        DeregisterUsersFromGroupRequest request
    ) => inner.DeregisterUsersFromGroupAsync(request);

    public Task<DeregisterRolesFromGroupResult> DeregisterRolesFromGroupAsync(
        DeregisterRolesFromGroupRequest request
    ) => inner.DeregisterRolesFromGroupAsync(request);

    public Task<DeregisterRolesFromUserResult> DeregisterRolesFromUserAsync(
        DeregisterRolesFromUserRequest request
    ) => inner.DeregisterRolesFromUserAsync(request);

    public Task<DeregisterApiKeyResult> DeregisterApiKeyAsync(DeregisterApiKeyRequest request) =>
        inner.DeregisterApiKeyAsync(request);

    public Task<DeregisterRolesFromApiKeyResult> DeregisterRolesFromApiKeyAsync(
        DeregisterRolesFromApiKeyRequest request
    ) => inner.DeregisterRolesFromApiKeyAsync(request);

    public Task<DeregisterApiKeysFromGroupResult> DeregisterApiKeysFromGroupAsync(
        DeregisterApiKeysFromGroupRequest request
    ) => inner.DeregisterApiKeysFromGroupAsync(request);

    public Task<DeregisterPermissionsFromRoleResult> DeregisterPermissionsFromRoleAsync(
        DeregisterPermissionsFromRoleRequest request
    ) => inner.DeregisterPermissionsFromRoleAsync(request);

    public Task<DeregisterBasicAuthResult> DeregisterBasicAuthAsync(
        DeregisterBasicAuthRequest request
    ) =>
        authorizationProvider.IsNonSystemUserContext()
            ? inner.DeregisterBasicAuthAsync(request)
            : Task.FromResult(
                new DeregisterBasicAuthResult(
                    DeregisterBasicAuthResultCode.UnauthorizedError,
                    "Unauthorized"
                )
            );

    public Task<DeregisterPasskeyResult> DeregisterPasskeyAsync(DeregisterPasskeyRequest request) =>
        authorizationProvider.IsNonSystemUserContext()
            ? inner.DeregisterPasskeyAsync(request)
            : Task.FromResult(
                new DeregisterPasskeyResult(
                    DeregisterPasskeyResultCode.UnauthorizedError,
                    "Unauthorized"
                )
            );
}
