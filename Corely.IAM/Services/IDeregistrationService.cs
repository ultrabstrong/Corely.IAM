using Corely.IAM.Models;

namespace Corely.IAM.Services;

public interface IDeregistrationService
{
    Task<DeregisterUserResult> DeregisterUserAsync();
    Task<DeregisterAccountResult> DeregisterAccountAsync(DeregisterAccountRequest request);
    Task<DeregisterAccountAccessResult> DeregisterAccountAccessAsync(
        DeregisterAccountAccessRequest request
    );
    Task<DeregisterGroupResult> DeregisterGroupAsync(DeregisterGroupRequest request);
    Task<DeregisterRoleResult> DeregisterRoleAsync(DeregisterRoleRequest request);
    Task<DeregisterApiKeyResult> DeregisterApiKeyAsync(DeregisterApiKeyRequest request);
    Task<DeregisterPermissionResult> DeregisterPermissionAsync(DeregisterPermissionRequest request);
    Task<DeregisterUserFromAccountResult> DeregisterUserFromAccountAsync(
        DeregisterUserFromAccountRequest request
    );
    Task<DeregisterUsersFromGroupResult> DeregisterUsersFromGroupAsync(
        DeregisterUsersFromGroupRequest request
    );
    Task<DeregisterRolesFromGroupResult> DeregisterRolesFromGroupAsync(
        DeregisterRolesFromGroupRequest request
    );
    Task<DeregisterRolesFromUserResult> DeregisterRolesFromUserAsync(
        DeregisterRolesFromUserRequest request
    );
    Task<DeregisterRolesFromApiKeyResult> DeregisterRolesFromApiKeyAsync(
        DeregisterRolesFromApiKeyRequest request
    );
    Task<DeregisterApiKeysFromGroupResult> DeregisterApiKeysFromGroupAsync(
        DeregisterApiKeysFromGroupRequest request
    );
    Task<DeregisterPermissionsFromRoleResult> DeregisterPermissionsFromRoleAsync(
        DeregisterPermissionsFromRoleRequest request
    );
    Task<DeregisterBasicAuthResult> DeregisterBasicAuthAsync(DeregisterBasicAuthRequest request);
    Task<DeregisterPasskeyResult> DeregisterPasskeyAsync(DeregisterPasskeyRequest request);
}
