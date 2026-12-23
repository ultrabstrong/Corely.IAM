# IModificationService

Updates entity properties for accounts, users, groups, roles and permissions, and rotates account and user keys.

## Methods

| Method | Parameters | Returns |
|--------|-----------|---------|
| `ModifyAccountAsync` | `UpdateAccountRequest` | `ModifyResult` |
| `ModifyUserAsync` | `UpdateUserRequest` | `ModifyResult`; an email change needs `Proof` |
| `ModifyGroupAsync` | `UpdateGroupRequest` | `ModifyResult` |
| `ModifyApiKeyAsync` | `UpdateApiKeyRequest` | `ModifyResult` |
| `RotateApiKeySecretAsync` | `RotateApiKeySecretRequest` | `RotateApiKeySecretResult` |
| `ModifyRoleAsync` | `UpdateRoleRequest` | `ModifyResult` |
| `ModifyPermissionAsync` | `UpdatePermissionRequest` | `ModifyResult` |
| `RotateAccountKeyAsync` | `RotateAccountKeyRequest` | `ModifyResult` |
| `RotateCompromisedAccountKeyAsync` | `RotateCompromisedAccountKeyRequest` | `CompromiseAccountKeyResult`; rotates and marks the old key compromised, see [Key Management](../security/key-management.md#compromised-keys) |
| `MarkAccountKeyCompromisedAsync` | `MarkAccountKeyCompromisedRequest` | `CompromiseAccountKeyResult`; marks an older version compromised |
| `RotateCurrentUserKeyAsync` | `KeyType` | `ModifyResult` |
| `ModifyPasswordAsync` | `ModifyPasswordRequest` | `ModifyPasswordResult` |

## Usage

```csharp
var result = await modificationService.ModifyAccountAsync(
    new UpdateAccountRequest(accountId, "New Account Name"));

if (result.ResultCode == ModifyResultCode.Success)
{
    // Account updated
}
```

```csharp
var result = await modificationService.ModifyUserAsync(
    new UpdateUserRequest(userId, "newusername", currentEmail));
```

```csharp
var result = await modificationService.RotateAccountKeyAsync(
    new RotateAccountKeyRequest(accountId, KeyType.AsymmetricSignature));
```

Rotation is covered in [Key Management](../security/key-management.md#rotation).

## Email Changes

A signed in session alone cannot change an email. `Proof` carries the current password, or nothing for a
user with no password who has just signed in again with a linked identity, and a second factor when the
user has one. A username change alone needs no proof.

```csharp
var result = await modificationService.ModifyUserAsync(
    new UpdateUserRequest(userId, username, "newemail@example.com")
    {
        Proof = new AccountKeyProof(currentPassword, secondFactorCode),
    });
```

| Current email | Link sender | Outcome |
|---------------|-------------|---------|
| Confirmed | Registered | `EmailConfirmationPending`: the current email stays in use until the link sent to the new one is confirmed. A username in the same request is saved at once |
| Confirmed | None | `Success`: the email changes at once, unconfirmed |
| Not confirmed | Either | `Success`: the email changes at once, unconfirmed |

`ResendCooldownError` and `EmailNotSentError` change nothing. `Proof` is never serialized, so it is not
logged and does not bind from JSON. See [IEmailVerificationService](email-verification.md).

## Password Changes

A signed in session alone cannot change or remove a password. `ModifyPasswordAsync` and
`IDeregistrationService.DeregisterBasicAuthAsync` take the current password, and when the user has a
second factor, a code, a recovery code or a passkey assertion. `IRegistrationService.RegisterPasswordAsync`,
which adds a first password, takes the second factor too. A recovery code is consumed, as at sign in.

```csharp
var result = await modificationService.ModifyPasswordAsync(
    new ModifyPasswordRequest(currentPassword, newPassword, SecondFactorCode: code));
```

## Passkeys

`ModifyPasskeyAsync(UpdatePasskeyRequest)` renames one of the caller's passkeys. See
[Two Factor Authentication](../mfa.md#passkeys).

A wrong current password counts toward `MaxLoginAttempts` like a failed sign in, and a locked out user
gets `UserLockedError` until `LockoutCooldownSeconds` passes.

## Authorization

- **Service level**: requires account context
- **Processor level**: CRUDX Update permission on the target resource type
- **Key rotation**: account keys need Update on the account; user keys are a self operation, so only the signed in user rotates their own and system context is refused
- **Password change**: a self operation; system context is refused
- **User change**: a user modifies only their own user; system context is refused

## Notes

- `ModifyPermissionAsync` changes only a permission's description, its name, and works on system-defined permissions too. A permission's type, resource ID and actions never change; delete and recreate instead
- Update requests include the entity ID and the new property values
- Validation runs before the update, and invalid data returns a validation error code
