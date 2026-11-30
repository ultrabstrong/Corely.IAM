# Migrating to Corely.IAM.Web 12.0

Corely.IAM.Web 12.0 goes with Corely.IAM 8.0: passkeys as a second factor, and recovery codes that
back up any second factor. See [Migrating to Corely.IAM 8.0](MIGRATION-8.0.md) first.

## What breaks

| Before | After |
|--------|-------|
| `TotpSection` showed the recovery code count and regenerated codes | `RecoveryCodesSection` does, after a second factor; `TotpSection` covers the authenticator app only, takes a `Revision`, and asks a user with a passkey for a second factor before setup |
| `PasswordSection` read TOTP status itself and asked for an authenticator code | It takes a `Revision` and asks for any second factor through `SecondFactorInput` |
| `EncryptionSigningPanel.RevealKeyAsync`: `Func<KeyType, string?, string?, Task<RevealAccountKeyResult>>` | `Func<KeyType, string?, string?, PasskeyAssertion?, Task<RevealAccountKeyResult>>` |
| `EncryptionSigningPanel.RotateCompromisedKeyAsync`: `Func<KeyType, string?, string?, Task<CompromiseAccountKeyResult>>` | `Func<KeyType, string?, string?, PasskeyAssertion?, Task<CompromiseAccountKeyResult>>` |
| `EncryptionSigningPanel.MarkKeyCompromisedAsync`: `Func<KeyType, int, string?, string?, Task<CompromiseAccountKeyResult>>` | `Func<KeyType, int, string?, string?, PasskeyAssertion?, Task<CompromiseAccountKeyResult>>` |
| The verify MFA page read the challenge token from `TempData["MfaChallengeToken"]` | `VerifyMfaModel.RedirectFor(page, result, returnUrl)` stores it with the passkey details |

## What to do

1. A page of your own that composes the profile sections adds `PasskeySection` and
   `RecoveryCodesSection`, gives the sections a `Revision` it bumps after any change, and passes it to
   `TotpSection` and `PasswordSection` too. It passes the codes `TotpSection` and `PasskeySection`
   raise through `OnRecoveryCodesIssued` to `RecoveryCodesSection.IssuedCodes`, where they are shown. See [Host App Integration](Corely.IAM.Web/Docs/setup.md#simple-apps).
2. A host passing the key proof functions to `EncryptionSigningPanel` adds the `PasskeyAssertion?`
   parameter and passes it on to `RevealAccountKeyRequest` or `AccountKeyProof`.
3. A sign in page of your own that redirects to `/verify-mfa` calls `VerifyMfaModel.RedirectFor`.
4. A host with a strict Content Security Policy allows `passkey.js` as a module script from its own
   origin, like the other scripts under `_content/Corely.IAM.Web/js`.
