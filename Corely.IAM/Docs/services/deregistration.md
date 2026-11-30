# IDeregistrationService

Deletes entities and removes relationships between entities.

## Methods

| Method | Parameters | Returns |
|--------|-----------|---------|
| `DeregisterUserAsync` | *(none; uses current user context)* | `DeregisterUserResult` |
| `DeregisterAccountAsync` | `DeregisterAccountRequest` | `DeregisterAccountResult` |
| `DeregisterAccountAccessAsync` | `DeregisterAccountAccessRequest` | `DeregisterAccountAccessResult` |
| `DeregisterGroupAsync` | `DeregisterGroupRequest` | `DeregisterGroupResult` |
| `DeregisterApiKeyAsync` | `DeregisterApiKeyRequest` | `DeregisterApiKeyResult` |
| `DeregisterRoleAsync` | `DeregisterRoleRequest` | `DeregisterRoleResult` |
| `DeregisterPermissionAsync` | `DeregisterPermissionRequest` | `DeregisterPermissionResult` |
| `DeregisterUserFromAccountAsync` | `DeregisterUserFromAccountRequest` | `DeregisterUserFromAccountResult` |
| `DeregisterUsersFromGroupAsync` | `DeregisterUsersFromGroupRequest` | `DeregisterUsersFromGroupResult` |
| `DeregisterRolesFromGroupAsync` | `DeregisterRolesFromGroupRequest` | `DeregisterRolesFromGroupResult` |
| `DeregisterRolesFromUserAsync` | `DeregisterRolesFromUserRequest` | `DeregisterRolesFromUserResult` |
| `DeregisterRolesFromApiKeyAsync` | `DeregisterRolesFromApiKeyRequest` | `DeregisterRolesFromApiKeyResult` |
| `DeregisterApiKeysFromGroupAsync` | `DeregisterApiKeysFromGroupRequest` | `DeregisterApiKeysFromGroupResult` |
| `DeregisterPermissionsFromRoleAsync` | `DeregisterPermissionsFromRoleRequest` | `DeregisterPermissionsFromRoleResult` |
| `DeregisterBasicAuthAsync` | `DeregisterBasicAuthRequest` | `DeregisterBasicAuthResult` |
| `DeregisterPasskeyAsync` | `DeregisterPasskeyRequest` | `DeregisterPasskeyResult`: needs a second factor; see [Two Factor Authentication](../mfa.md#passkeys) |

> **Note:** unlinking an identity provider is on `IFederatedIdentityService`. See [Federated Sign-In](../federated-sign-in.md).

## Usage

### Delete the Current User

```csharp
var result = await deregistrationService.DeregisterUserAsync();
```

Operates on the authenticated user, so no user ID parameter is needed.

### Delete the Current Account

```csharp
var result = await deregistrationService.DeregisterAccountAsync(
    new DeregisterAccountRequest(accountId));
```

Deletes the specified account after service-level account-context validation.

A host that called `IAMOptions.PurgeAccountDataOnDeletion()` also deletes, before the account row, every audit entry, auth token and MFA challenge carrying the account's id. The deletion's own audit entry is then written without the account name, so nothing of the account remains but its id in that one entry.

### Close an Account Before Deleting It

```csharp
var result = await deregistrationService.DeregisterAccountAccessAsync(
    new DeregisterAccountAccessRequest(accountId));
```

Removes every member, the sole owner included, deletes the account's API keys and revokes its pending invitations, so nobody can reach the account while a host removes its own data. It needs what deleting the account needs (`Delete` on the account, in that account), refuses the platform account, and leaves the account row for `DeregisterAccountAsync`.

### Remove Users from a Group

```csharp
var result = await deregistrationService.DeregisterUsersFromGroupAsync(
    new DeregisterUsersFromGroupRequest(groupId, [userId1, userId2]));
```

### Remove a User from an Account

```csharp
var result = await deregistrationService.DeregisterUserFromAccountAsync(
    new DeregisterUserFromAccountRequest(userId, accountId));
```

Removes the specified user from the specified account. The same API supports both self-service removal and admin removal: self-removal passes the current user's ID, while admin removal targets another user in the account.

## Authorization

- **Service level**: requires user context for user deletion; requires account context for account-scoped relationship methods; `DeregisterUserFromAccountAsync` also allows the current user to remove themselves
- **Processor level**: CRUDX Delete permission checks on the target resource type

## Notes

- Entity deletion manually clears M:M relationship collections before deleting (SQL Server constraint: no cascade deletes on M:M)
- `DeregisterUserAsync` and `DeregisterAccountAsync` use the current context, so they cannot target arbitrary users/accounts
- `DeregisterUserFromAccountAsync` is the single account-removal API for both self-service and admin flows
