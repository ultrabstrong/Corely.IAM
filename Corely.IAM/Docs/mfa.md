# Two Factor Authentication

A user can turn on two kinds of second factor: an authenticator app (TOTP, RFC 6238) and passkeys
(WebAuthn). Either is enough, and a user may have both. Once any second factor is on, every sign in
(password and identity providers alike) asks for one after the first step. Recovery codes stand in
for either kind.

## Features

- **TOTP**: HMAC-SHA1, 6 digit codes, 30 second period, 1 step tolerance, each code accepted once
- **Passkeys**: any number per user, ES256 or RS256, `none` attestation, checked without a third
  party library
- **Recovery codes**: single use `XXXX-XXXX` codes that belong to the user, not to one factor
- **A preferred factor**: when a user has both kinds, sign in offers the one they chose first
- **Two phase sign in**: credentials, then a second factor challenge, then the session

## Authenticator app

```csharp
var enable = await mfaService.EnableTotpAsync(new EnableTotpRequest());
// enable.Secret and enable.SetupUri for the authenticator app
// enable.RecoveryCodes when this is the user's first second factor, otherwise null

var confirm = await mfaService.ConfirmTotpAsync(new ConfirmTotpRequest("123456"));
var disable = await mfaService.DisableTotpAsync(new DisableTotpRequest("123456"));
```

The secret is shown once. Nothing returns it again.

A code is accepted once: after it works, it and every code from an earlier 30 second step are
refused, including the code that confirmed setup. Wrong codes are counted wherever a code is checked
(sign in, proving it is you, confirming and turning off the app). After `MaxLoginAttempts` of them,
every authenticator code is refused for `LockoutCooldownSeconds`, right or wrong; a right code before
then clears the count. Only code entry stops: passwords, passkeys and recovery codes still work.

## Passkeys

Passkeys need a relying party: the site's domain and a name, both [security
settings](platform.md#where-security-settings-come-from). With no domain, no passkey can be added or
used. A passkey response is accepted only from that exact host over `https://` on the default port (or
`localhost` on any port, over either scheme), never from a subdomain or another port, so a page on
another host or port of the same site cannot use one. Changing the
domain stops every passkey.

Adding one is two calls around the browser's `navigator.credentials.create`:

```csharp
var start = await registrationService.StartPasskeyRegistrationAsync(
    new StartPasskeyRegistrationRequest(SecondFactorCode: "123456"));
// start.OptionsJson goes to the browser; its result comes back as a PasskeyAttestation

var registered = await registrationService.RegisterPasskeyAsync(
    new RegisterPasskeyRequest(attestation));
// registered.RecoveryCodes when this is the user's first second factor
```

The second factor is checked at the start, before the browser makes anything, so a wrong code never
leaves a passkey on the device that the site does not know. Only a started registration can finish.
A passkey added without a `Name` is called "Passkey 1", or the lowest number not already taken;
`ModifyPasskeyAsync` renames it.

```csharp
```

The attestation carries the browser's `getPublicKey()`, `getPublicKeyAlgorithm()`,
`getAuthenticatorData()`, `getTransports()` and `clientDataJSON`, base64url. IAM checks the
challenge, the origin, the domain hash, that the user was present, that the backup flags are a
combination an authenticator can report, that the key is the one inside the authenticator data, and
that it matches the algorithm (P-256 for ES256). Every passkey is made discoverable, with a random user handle that is never the user's id
or username, and records whether the device verified the user (fingerprint, face or PIN).

```csharp
var list = await retrievalService.ListPasskeysAsync();
await modificationService.ModifyPasskeyAsync(new UpdatePasskeyRequest(passkeyId, "Phone"));
await deregistrationService.DeregisterPasskeyAsync(
    new DeregisterPasskeyRequest(passkeyId, SecondFactorCode: "123456"));
```

Removing a passkey needs a second factor: a code, a recovery code, or another passkey assertion.
Every challenge is single use and expires with the code prompt timeout.

Corely.IAM.Web's `passkey.js` holds the browser half: `create` and `get` turn the options into the
browser's buffers and its results back into the shapes above.

## Sign in

When the user has any second factor, `SignInAsync` returns `MfaRequiredChallenge` with
`SecondFactors`: which kinds the user has and the one to offer first.

```csharp
var signIn = await authenticationService.SignInAsync(request);

if (signIn.ResultCode == SignInResultCode.MfaRequiredChallenge)
{
    // A code
    var result = await authenticationService.VerifyMfaAsync(
        new VerifyMfaRequest(signIn.MfaChallengeToken!, "123456"));

    // Or a passkey
    var start = await authenticationService.StartPasskeyMfaAsync(
        new StartPasskeyMfaRequest(signIn.MfaChallengeToken!));
    var result = await authenticationService.VerifyMfaAsync(
        new VerifyMfaRequest(signIn.MfaChallengeToken!, null, assertion));
}
```

A failed passkey counts toward the challenge's attempt limit like a wrong code.
`CompleteFederatedSignInAsync` behaves the same way.

## Proving it is you again

Adding a passkey, setting up an authenticator app, regenerating recovery codes, changing or removing
a password, changing an email, removing a passkey, and revealing or compromising an account key ask
for the second factor again when the user has one. A session alone never adds a factor: someone
holding a stolen cookie cannot enroll their own passkey or read new recovery codes. A user with no
second factor yet adds their first without one. A recovery code is accepted here too, so someone who
lost the device holding their only factor can sign in with one and enroll a new device;
Corely.IAM.Web offers it only behind a "Use a recovery code instead" link. Each request takes
`SecondFactorCode` or a `PasskeyAssertion`; `IMfaService.StartPasskeyReauthenticationAsync()`
returns the options for the assertion. A missing factor returns `SecondFactorRequiredError`, a wrong
one `InvalidSecondFactorError`.

## Status, preference and recovery codes

```csharp
var status = await mfaService.GetSecondFactorStatusAsync();
// status.TotpEnabled, status.PasskeyCount, status.PreferredSecondFactor,
// status.RemainingRecoveryCodes, status.PasskeysAvailable

await mfaService.ModifyPreferredSecondFactorAsync(
    new UpdatePreferredSecondFactorRequest(SecondFactor.Passkey));

var codes = await mfaService.RegenerateRecoveryCodesAsync(
    new RegenerateRecoveryCodesRequest(SecondFactorCode: "123456"));
```

A preference needs both kinds and is cleared when the user is left with one. Recovery codes are
issued with the first second factor, kept while any remains, and deleted with the last. Regenerating
them replaces the old set. The number per set is `RecoveryCodeCount`.

## Challenges

| | Sign in challenge | Passkey challenge |
|--|--|--|
| Lifetime | The code prompt timeout | The code prompt timeout |
| Use | Single use, five failed attempts at most | Single use, tied to its purpose and, for sign in, to its sign in challenge |
| Table | `MfaChallenges` | `PasskeyChallenges` |

## DevTools Commands

```
totp enable [code]                   # Enable TOTP (a recovery code when a passkey is on), outputs secret + URI
totp confirm <code>                  # Confirm TOTP setup with authenticator code
totp disable <code>                  # Disable TOTP (requires valid code)
totp status                          # Show second factor status and remaining recovery codes
totp regenerate-codes <code>         # Regenerate recovery codes (authenticator or recovery code)
totp generate-code <secret>          # (Standalone) Generate a TOTP code from a secret
totp validate-code <secret> <code>   # (Standalone) Validate a TOTP code
auth verify-mfa <token> <code>       # Complete MFA verification after sign-in
```

A terminal has no authenticator, so DevTools has no passkey commands.

## Database Tables

| Table | Purpose |
|-------|---------|
| `TotpAuths` | TOTP configuration per user (encrypted secret, enabled flag) |
| `Passkeys` | Each passkey's credential id, public key, algorithm, sign count, name and last use |
| `RecoveryCodes` | Recovery code hashes per user |
| `MfaChallenges` | Short lived sign in challenges |
| `PasskeyChallenges` | Short lived passkey challenges |
