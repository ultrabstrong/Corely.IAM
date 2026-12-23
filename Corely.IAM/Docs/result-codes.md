# Result Codes

Complete reference of all result code enums across Corely.IAM.

## Common Result Codes

### RetrieveResultCode

| Code | Meaning |
|------|---------|
| `Success` | Entity found |
| `NotFoundError` | Entity not found |
| `UnauthorizedError` | Insufficient permissions |

### ModifyResultCode

| Code | Meaning |
|------|---------|
| `Success` | Update applied |
| `NotFoundError` | Entity not found |
| `UnauthorizedError` | Insufficient permissions |
| `SystemDefinedError` | Cannot modify system-defined entity |
| `ValidationError` | Input validation failed |
| `UsernameExistsError` | Username already taken |
| `EmailExistsError` | Email already in use |
| `BasicAuthNotFoundError` | Email change: the user has no password |
| `InvalidCurrentPasswordError` | Email change: current password missing or wrong. A wrong one counts toward the sign in lockout |
| `UserLockedError` | Email change: user is locked out after too many failed attempts |
| `SecondFactorRequiredError` | Email change: the user has a second factor and none was given |
| `InvalidSecondFactorError` | Email change: the code, recovery code or passkey did not check out |
| `FederatedSignInRequiredError` | Email change: a user with no password must sign in again with a linked identity |
| `NoReauthenticationMethodError` | Email change: the user has neither a password nor a linked identity |
| `ResendCooldownError` | Email change: a link went out within the resend wait; nothing changed |
| `EmailNotSentError` | Email change: the link could not be sent; nothing changed |
| `EmailConfirmationPending` | Email change: a link went to the new email; the current one stays in use until it is confirmed |

## Account Result Codes

### CreateAccountResultCode

| Code | Meaning |
|------|---------|
| `Success` | Account created |
| `AccountExistsError` | Account name already exists |
| `UserOwnerNotFoundError` | Owner user not found |
| `ValidationError` | Input validation failed |

### RegisterAccountResultCode

| Code | Meaning |
|------|---------|
| `Success` | Account registered with its owner |
| `AccountCreationError` | Account creation failed for a reason other than the two below |
| `AccountExistsError` | Account name already exists |
| `SystemRoleAssignmentError` | Owner roles could not be assigned |
| `UnauthorizedError` | Insufficient permissions |

### DeleteAccountResultCode

| Code | Meaning |
|------|---------|
| `Success` | Account deleted |
| `AccountNotFoundError` | Account not found |
| `PlatformAccountError` | The platform account cannot be deleted |
| `UnauthorizedError` | Insufficient permissions |

## User Result Codes

### CreateUserResultCode

| Code | Meaning |
|------|---------|
| `Success` | User created |
| `UserExistsError` | Username already taken |
| `ValidationError` | Input validation failed |

### DeleteUserResultCode

| Code | Meaning |
|------|---------|
| `Success` | User deleted |
| `UserNotFoundError` | User not found |
| `UserIsSoleAccountOwnerError` | Cannot delete sole owner |
| `UnauthorizedError` | Insufficient permissions |

## Group Result Codes

### CreateGroupResultCode

| Code | Meaning |
|------|---------|
| `Success` | Group created |
| `GroupExistsError` | Group name exists in account |
| `AccountNotFoundError` | Account not found |
| `PlatformAccountError` | The platform account cannot be deleted |
| `UnauthorizedError` | Insufficient permissions |
| `ValidationError` | Input validation failed |

### DeleteGroupResultCode

| Code | Meaning |
|------|---------|
| `Success` | Group deleted |
| `GroupNotFoundError` | Group not found |
| `GroupHasSoleOwnersError` | Contains sole account owner |
| `UnauthorizedError` | Insufficient permissions |

## Role Result Codes

### CreateRoleResultCode

| Code | Meaning |
|------|---------|
| `Success` | Role created |
| `RoleExistsError` | Role name exists in account |
| `AccountNotFoundError` | Account not found |
| `PlatformAccountError` | The platform account cannot be deleted |
| `UnauthorizedError` | Insufficient permissions |
| `ValidationError` | Input validation failed |

### DeleteRoleResultCode

| Code | Meaning |
|------|---------|
| `Success` | Role deleted |
| `RoleNotFoundError` | Role not found |
| `SystemDefinedRoleError` | Cannot delete system role |
| `UnauthorizedError` | Insufficient permissions |

## Permission Result Codes

### CreatePermissionResultCode

| Code | Meaning |
|------|---------|
| `Success` | Permission created |
| `PermissionExistsError` | The account already has a permission with the same type, resource ID and actions. The message names it and gives its ID |
| `AccountNotFoundError` | Account not found |
| `PlatformAccountError` | The platform account cannot be deleted |
| `UnauthorizedError` | Insufficient permissions |
| `ValidationError` | Invalid resource type or no CRUDX flags |

### DeletePermissionResultCode

| Code | Meaning |
|------|---------|
| `Success` | Permission deleted |
| `PermissionNotFoundError` | Permission not found |
| `SystemDefinedPermissionError` | Cannot delete system permission |
| `UnauthorizedError` | Insufficient permissions |

## BasicAuth Result Codes

### CreateBasicAuthResultCode

| Code | Meaning |
|------|---------|
| `Success` | Credentials created |
| `BasicAuthExistsError` | User already has credentials |
| `PasswordValidationError` | Password doesn't meet requirements |
| `ValidationError` | Input validation failed |

### VerifyBasicAuthResultCode

| Code | Meaning |
|------|---------|
| `Success` | Verification complete |
| `UserNotFoundError` | User not found |
| `UnauthorizedError` | Insufficient permissions |

## Authentication Result Codes

### SignInResultCode

| Code | Meaning |
|------|---------|
| `Success` | Authentication succeeded |
| `UserNotFoundError` | Username not found |
| `UserLockedError` | Account locked (too many failures) |
| `PasswordMismatchError` | Incorrect password |
| `SignatureKeyNotFoundError` | User signature key missing |
| `AccountNotFoundError` | Target account not found |
| `InvalidAuthTokenError` | Token generation failed |
| `MfaRequiredChallenge` | The user has a second factor; a challenge was issued, with `SecondFactors` saying which kinds |
| `InvalidMfaCodeError` | The code, recovery code or passkey did not check out |
| `MfaChallengeExpiredError` | MFA challenge expired or already used |
| `TwoFactorRequiredError` | A platform member with no second factor tried to enter the platform account or an account they do not belong to |

### UserAuthTokenValidationResultCode

| Code | Meaning |
|------|---------|
| `Success` | Token valid |
| `InvalidTokenFormat` | Not a readable JWT |
| `MissingUserIdClaim` | No `sub` claim, or one that is not a GUID |
| `MissingDeviceIdClaim` | No `device_id` claim |
| `TokenValidationFailed` | Unknown user, missing or unreadable `jti`, token not tracked, revoked or expired, or a bad signature, issuer or audience |

### RenewAuthTokenResultCode

| Code | Meaning |
|------|---------|
| `Success` | New access and refresh tokens issued |
| `InvalidAuthTokenError` | Refresh token malformed, unknown, wrong or revoked |
| `UserNotFoundError` | User from the session not found |
| `SignatureKeyNotFoundError` | User signature key missing |
| `AccountNotFoundError` | The session's account is no longer reachable |
| `SessionExpiredError` | Idle timeout or session lifetime passed |
| `TwoFactorRequiredError` | A platform member removed their last second factor while in an account they do not belong to |
| `RefreshTokenReusedError` | A spent refresh token came back after the reuse grace; the session was ended |
| `RefreshTokenAlreadyRotatedError` | Another renewal spent the token moments ago; the session continues |

### DeleteExpiredAuthTokensResultCode

| Code | Meaning |
|------|---------|
| `Success` | Expired token rows deleted |
| `UnauthorizedError` | Not in system context |

## OpenID Provider Result Codes

### IssueOAuthAuthorizationCodeResultCode

| Code | Meaning |
|------|---------|
| `Success` | Code issued |
| `ValidationError` | A field is too long, the code challenge is not a base64url SHA-256 hash, or a scope is not supported |
| `UnauthorizedError` | No signed in user acting for themselves (system context and API keys are refused) |
| `NoAccountError` | The user has not chosen an account |

### RedeemOAuthAuthorizationCodeResultCode

Every code but `ValidationError` answers `invalid_grant` at the token endpoint, so a client cannot tell
why a code was refused.

| Code | Meaning |
|------|---------|
| `Success` | Session started |
| `ValidationError` | The client, redirect URI, code verifier or issuer is missing |
| `InvalidCodeError` | No such code, or the secret does not match |
| `CodeExpiredError` | Older than 60 seconds |
| `CodeAlreadyRedeemedError` | Used before; the session it started is ended |
| `ClientMismatchError` | Issued to another client |
| `RedirectUriMismatchError` | Issued for another redirect URI |
| `VerifierMismatchError` | The PKCE verifier does not match the challenge |
| `UserNotFoundError` | The user was deleted since |
| `AccountAccessError` | The user can no longer enter the account |

## Invitation Result Codes

### CreateInvitationResultCode

| Code | Meaning |
|------|---------|
| `Success` | Invitation created |
| `AccountNotFoundError` | Account not found |
| `PlatformAccountError` | The platform account cannot be deleted |
| `ValidationError` | Invalid email or parameters |
| `UnauthorizedError` | Insufficient permissions |
| `UserAlreadyInAccountError` | User already in account |

### AcceptInvitationResultCode

| Code | Meaning |
|------|---------|
| `Success` | Invitation accepted, user added to account |
| `InvitationNotFoundError` | Invalid token |
| `InvitationExpiredError` | Token expired |
| `InvitationRevokedError` | Token revoked |
| `InvitationAlreadyAcceptedError` | Already used |
| `AddToAccountError` | Failed to add user to account |
| `EmailMismatchError` | Email doesn't match authenticated user |
| `UnauthorizedError` | No authenticated user context (system context not allowed) |

### RevokeInvitationResultCode

| Code | Meaning |
|------|---------|
| `Success` | Invitation revoked |
| `InvitationNotFoundError` | Invitation not found |
| `InvitationAlreadyAcceptedError` | Cannot revoke an already-accepted invitation |
| `UnauthorizedError` | Insufficient permissions |

## TOTP Result Codes

### EnableTotpResultCode

| Code | Meaning |
|------|---------|
| `Success` | TOTP setup initiated; the secret is returned, and recovery codes when this is the first second factor |
| `AlreadyEnabledError` | TOTP is already enabled for this user |
| `SecondFactorRequiredError` | The user has a second factor and none was given |
| `InvalidSecondFactorError` | The code, recovery code or passkey did not check out |
| `UnauthorizedError` | No authenticated user context (system context not allowed) |

### ConfirmTotpResultCode

| Code | Meaning |
|------|---------|
| `Success` | TOTP confirmed and enabled |
| `NotFoundError` | No TOTP setup found |
| `AlreadyEnabledError` | TOTP is already confirmed |
| `InvalidCodeError` | TOTP code does not match |
| `UnauthorizedError` | No authenticated user context (system context not allowed) |

### DisableTotpResultCode

| Code | Meaning |
|------|---------|
| `Success` | TOTP disabled and removed; recovery codes go too when no second factor remains |
| `NotFoundError` | TOTP is not enabled |
| `InvalidCodeError` | TOTP code does not match |
| `UnauthorizedError` | No authenticated user context (system context not allowed) |

### SecondFactorStatusResultCode

| Code | Meaning |
|------|---------|
| `Success` | Status retrieved |
| `UnauthorizedError` | No authenticated user context (system context not allowed) |

### RegenerateRecoveryCodesResultCode

| Code | Meaning |
|------|---------|
| `Success` | New recovery codes generated; the old set no longer works |
| `NoSecondFactorError` | The user has no second factor for recovery codes to back up |
| `SecondFactorRequiredError` | The user has a second factor and none was given |
| `InvalidSecondFactorError` | The code, recovery code or passkey did not check out |
| `UnauthorizedError` | No authenticated user context (system context not allowed) |

## Passkey Result Codes

### StartPasskeyRegistrationResultCode

| Code | Meaning |
|------|---------|
| `Success` | Creation options returned |
| `PasskeysNotConfiguredError` | No passkey domain is set |
| `UserNotFoundError` | The user no longer exists |
| `SecondFactorRequiredError` | The user has a second factor and none was given |
| `InvalidSecondFactorError` | The code, recovery code or passkey did not check out |
| `UnauthorizedError` | No authenticated user context (system context not allowed) |

### RegisterPasskeyResultCode

| Code | Meaning |
|------|---------|
| `Success` | Passkey stored; recovery codes returned when it is the first second factor |
| `PasskeysNotConfiguredError` | No passkey domain is set |
| `ChallengeNotFoundError` | The challenge is unknown, expired, used or someone else's |
| `InvalidAttestationError` | The browser's response did not check out |
| `CredentialExistsError` | This passkey is already registered |
| `ValidationError` | Overlong name |
| `UnauthorizedError` | No authenticated user context (system context not allowed) |

### DeregisterPasskeyResultCode

| Code | Meaning |
|------|---------|
| `Success` | Passkey removed |
| `NotFoundError` | No such passkey belongs to the user |
| `SecondFactorRequiredError` | No second factor was given |
| `InvalidSecondFactorError` | The code, recovery code or passkey did not check out |
| `UnauthorizedError` | No authenticated user context (system context not allowed) |

### StartPasskeyVerificationResultCode

| Code | Meaning |
|------|---------|
| `Success` | Request options returned |
| `PasskeysNotConfiguredError` | No passkey domain is set |
| `NoPasskeysError` | The user has no passkey |
| `MfaChallengeExpiredError` | The sign in challenge is unknown, expired, used or out of attempts |
| `UnauthorizedError` | No authenticated user context (system context not allowed) |

## Federated Identity Result Codes

`CompleteFederatedSignInResultCode` and `StartFederatedSignInResultCode` are listed in
[Federated Sign-In](federated-sign-in.md#result-codes).

### UnlinkFederatedIdentityResultCode

| Code | Meaning |
|------|---------|
| `Success` | Identity unlinked |
| `NotLinkedError` | No identity at that provider is linked |
| `LastAuthMethodError` | Cannot unlink the only way to sign in |
| `UnauthorizedError` | No authenticated user context (system context not allowed) |

### AuthMethodsResultCode

| Code | Meaning |
|------|---------|
| `Success` | Auth methods retrieved |
| `UnauthorizedError` | No authenticated user context (system context not allowed) |

### RegisterPasswordResultCode

| Code | Meaning |
|------|---------|
| `Success` | Password added |
| `BasicAuthExistsError` | User already has a password; change it with `ModifyPasswordAsync` |
| `SecondFactorRequiredError` | The user has a second factor and none was given |
| `InvalidSecondFactorError` | The code, recovery code or passkey did not check out |
| `PasswordValidationError` | Password doesn't meet requirements |
| `ValidationError` | Input validation failed |
| `UnauthorizedError` | No user context, or system context |

## BasicAuth Result Codes

### ModifyPasswordResultCode

| Code | Meaning |
|------|---------|
| `Success` | Password changed |
| `BasicAuthNotFoundError` | User has no password; add one with `RegisterPasswordAsync` |
| `InvalidCurrentPasswordError` | Current password missing or wrong. A wrong one counts toward the sign in lockout |
| `UserLockedError` | User is locked out after too many failed attempts |
| `SecondFactorRequiredError` | The user has a second factor and none was given |
| `InvalidSecondFactorError` | The code, recovery code or passkey did not check out |
| `PasswordValidationError` | New password doesn't meet requirements |
| `ValidationError` | Input validation failed |
| `UnauthorizedError` | No user context, or system context |

### DeregisterBasicAuthResultCode

| Code | Meaning |
|------|---------|
| `Success` | Password authentication removed |
| `NotFoundError` | User has no basic auth credentials |
| `LastAuthMethodError` | Cannot remove the only authentication method |
| `InvalidCurrentPasswordError` | Current password missing or wrong. A wrong one counts toward the sign in lockout |
| `UserLockedError` | User is locked out after too many failed attempts |
| `SecondFactorRequiredError` | The user has a second factor and none was given |
| `InvalidSecondFactorError` | The code, recovery code or passkey did not check out |
| `UnauthorizedError` | No user context, or system context |
