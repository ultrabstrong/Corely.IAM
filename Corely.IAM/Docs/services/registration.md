# IRegistrationService

Creates entities, establishes relationships between entities, and manages invitations.

## Methods

| Method | Parameters | Returns |
|--------|-----------|---------|
| `RegisterUserAsync` | `RegisterUserRequest` | `RegisterUserResult` |
| `RegisterAccountAsync` | `RegisterAccountRequest` | `RegisterAccountResult` |
| `RegisterGroupAsync` | `RegisterGroupRequest` | `RegisterGroupResult` |
| `RegisterRoleAsync` | `RegisterRoleRequest` | `RegisterRoleResult` |
| `RegisterPermissionAsync` | `RegisterPermissionRequest` | `RegisterPermissionResult` |
| `RegisterApiKeyAsync` | `RegisterApiKeyRequest` | `RegisterApiKeyResult` |
| `RegisterUserWithAccountAsync` | `RegisterUserWithAccountRequest` | `RegisterUserWithAccountResult` |
| `RegisterUsersWithGroupAsync` | `RegisterUsersWithGroupRequest` | `RegisterUsersWithGroupResult` |
| `RegisterRolesWithGroupAsync` | `RegisterRolesWithGroupRequest` | `RegisterRolesWithGroupResult` |
| `RegisterRolesWithUserAsync` | `RegisterRolesWithUserRequest` | `RegisterRolesWithUserResult` |
| `RegisterPermissionsWithRoleAsync` | `RegisterPermissionsWithRoleRequest` | `RegisterPermissionsWithRoleResult` |
| `RegisterRolesWithApiKeyAsync` | `RegisterRolesWithApiKeyRequest` | `RegisterRolesWithApiKeyResult` |
| `RegisterApiKeysWithGroupAsync` | `RegisterApiKeysWithGroupRequest` | `RegisterApiKeysWithGroupResult` |
| `RegisterPasswordAsync` | `RegisterPasswordRequest` | `RegisterPasswordResult` |
| `StartPasskeyRegistrationAsync` | *(none)* | `StartPasskeyRegistrationResult`: options for the browser |
| `RegisterPasskeyAsync` | `RegisterPasskeyRequest` | `RegisterPasskeyResult`: recovery codes when it is the first second factor; see [Two Factor Authentication](../mfa.md#passkeys) |

`RegisterUserWithAccountAsync` runs only in system context, for hosts and tools that seed accounts. Anyone else joins an account by creating it or by accepting an invitation (`IInvitationService`).

> **Note:** TOTP and identity provider methods are on dedicated services. See [MFA](../mfa.md) (`IMfaService`) and [Federated Sign-In](../federated-sign-in.md) (`IFederatedSignInService`, `IFederatedIdentityService`).

## Usage

### Register a User

```csharp
var result = await registrationService.RegisterUserAsync(
    new RegisterUserRequest("jdoe", "jdoe@example.com", "P@ssw0rd!"));
```

### Create an Account

```csharp
var result = await registrationService.RegisterAccountAsync(
    new RegisterAccountRequest("Acme Corp"));
```

The creating user is automatically added to the account and assigned the Owner role.

### Create a Permission

```csharp
var result = await registrationService.RegisterPermissionAsync(
    new RegisterPermissionRequest(
        resourceType: User.RESOURCE_TYPE,
        resourceId: Guid.Empty,
        create: true, read: true, update: false, delete: false, execute: false,
        description: "Create and read users"));
```

### Assign Roles to a User

```csharp
var result = await registrationService.RegisterRolesWithUserAsync(
    new RegisterRolesWithUserRequest(userId, [roleId1, roleId2]));
```

### Create and Accept an Invitation

```csharp
var createResult = await registrationService.CreateInvitationAsync(
    new CreateInvitationRequest("newuser@example.com"));

var acceptResult = await registrationService.AcceptInvitationAsync(
    new AcceptInvitationRequest(invitationToken, "newuser", "P@ssw0rd!"));
```

## Authorization

- **Service level**: requires user context for entity creation; requires account context for relationship methods
- **Processor level**: CRUDX permission checks on the target resource type

## Notes

- `RegisterUserAsync` does not require authentication. It is the initial registration endpoint
- `RegisterAccountAsync` bootstraps an Owner role with its owner defaults (full CRUDX on the IAM types, the registered owner actions on host types) and assigns it to the creating user
- `RegisterPermissionAsync`, `RegisterPermissionsWithRoleAsync`, `RegisterRolesWithUserAsync`, `RegisterRolesWithGroupAsync` and `RegisterUsersWithGroupAsync` refuse to hand out permissions the caller does not hold. See [Granting](../authorization.md#granting)
- Relationship methods (e.g., `RegisterUsersWithGroupAsync`) are idempotent for already-existing relationships
