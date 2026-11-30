# Migrating to Corely.IAM 8.0

Passkeys join the authenticator app as a second factor. A user may have either or both, and recovery
codes now belong to the user and stand in for any second factor. `corely-iam-db` 8.0 and the 8.0
compiled models go with it. See [Two Factor Authentication](Corely.IAM/Docs/mfa.md).

## 1. Apply the migration

```powershell
corely-iam-db db migrate -p MsSql -c "your-connection-string"
```

`AddPasskeys` creates `Passkeys`, `PasskeyChallenges` and `RecoveryCodes`, copies every
`TotpRecoveryCodes` row into `RecoveryCodes` under its user (used codes stay used), drops
`TotpRecoveryCodes`, renames `PlatformSecuritySettings.TotpRecoveryCodeCount` to `RecoveryCodeCount`,
and adds the passkey settings and two user columns. Existing recovery codes keep working.

## 2. Rename the recovery code setting

```json
// 7.x
"SecurityOptions": { "TotpRecoveryCodeCount": 10 }

// 8.0
"SecurityOptions": { "RecoveryCodeCount": 10 }
```

`SecurityPolicy.TotpRecoveryCodeCount` and its `TOTP_RECOVERY_CODE_COUNT_*` limits become
`RecoveryCodeCount` and `RECOVERY_CODE_COUNT_*`, and `PlatformSetting.TotpRecoveryCodeCount` becomes
`PlatformSetting.RecoveryCodeCount`.

## 3. Turn on passkeys, if you want them

```json
"SecurityOptions": {
  "PasskeyRelyingPartyId": "example.com",
  "PasskeyRelyingPartyName": "Example"
}
```

With a platform account, set them on the Security page instead. Without a domain nothing about
passkeys appears and nothing changes for users.

## 4. Replace the renamed API

| 7.x | 8.0 |
|-----|-----|
| `IMfaService.GetTotpStatusAsync()` and `TotpStatusResult` | `IMfaService.GetSecondFactorStatusAsync()` and `SecondFactorStatusResult` (`TotpEnabled`, `PasskeyCount`, `PreferredSecondFactor`, `RemainingRecoveryCodes`, `PasskeysAvailable`) |
| `IMfaService.RegenerateTotpRecoveryCodesAsync()` and `RegenerateTotpRecoveryCodesResult` | `IMfaService.RegenerateRecoveryCodesAsync(RegenerateRecoveryCodesRequest)` and `RegenerateRecoveryCodesResult`; the request carries the second factor that proves it is the user |
| `IMfaService.EnableTotpAsync()` | `IMfaService.EnableTotpAsync(EnableTotpRequest)`; `new EnableTotpRequest()` for a user with no second factor, a recovery code or `PasskeyAssertion` for one with a passkey |
| `TotpCode` on `RegisterPasswordRequest`, `ModifyPasswordRequest`, `DeregisterBasicAuthRequest` | `SecondFactorCode`, with an optional `PasskeyAssertion` after it |
| `AccountKeyProof(currentPassword, totpCode)`, `RevealAccountKeyRequest(..., currentPassword, totpCode)` | The same positions take any second factor code, with an optional `PasskeyAssertion` after |
| `TotpRequiredError`, `InvalidTotpCodeError` on the password, reveal and compromise results | `SecondFactorRequiredError`, `InvalidSecondFactorError` |
| `VerifyMfaRequest(token, code)` | Unchanged for a code; `VerifyMfaRequest(token, null, assertion)` for a passkey |
| `EnableTotpResult.RecoveryCodes` always set | Set only when TOTP is the user's first second factor |
| Regenerating recovery codes needed only a session | It needs the second factor too: `SecondFactorRequiredError` without one, `InvalidSecondFactorError` for a wrong one |

`SignInResult` gains `SecondFactors`, saying which kinds the user has and which to offer first. A
platform member may now meet the two factor rule with a passkey.

## 5. Handle the new members

New methods sit on the existing services, so a host that implements or decorates one of them adds
these:

| Service | Methods |
|---------|---------|
| `IRegistrationService` | `StartPasskeyRegistrationAsync`, `RegisterPasskeyAsync` |
| `IRetrievalService` | `ListPasskeysAsync` |
| `IModificationService` | `ModifyPasskeyAsync` |
| `IDeregistrationService` | `DeregisterPasskeyAsync` |
| `IMfaService` | `ModifyPreferredSecondFactorAsync`, `StartPasskeyReauthenticationAsync` |
| `IAuthenticationService` | `StartPasskeyMfaAsync` |
| `IPlatformService` | `CountPasskeyOnlyUsersAsync` |

## 6. Know what else changed

- Confirming a user's email by taking the address back from a squatter now also removes the squatter's
  passkeys and recovery codes.
- TOTP setup and recovery code results are no longer written to trace logs.
