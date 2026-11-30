# Passkeys as a second factor

**Status:** built as Corely.IAM 8.0.0, Corely.IAM.CompiledModel.MsSql and .MySql 8.0.0,
Corely.IAM.DataAccessMigrations.Cli 8.0.0 and Corely.IAM.Web 12.0.0. See "As built" at the end.

A user can add passkeys (WebAuthn) as a second factor beside TOTP. Either one, or both, can be on;
the user picks which one sign in asks for first. Recovery codes move out of TOTP and back up any
second factor. Signing in with a passkey alone is not part of this plan (`Plans/Feature-Ideas.md`,
"Passwordless sign in with a passkey"), but every passkey this plan creates is already usable for it.

No third party library. WebAuthn's server side, for a second factor with `none` attestation, is a
few fixed byte layouts, a JSON document and one signature check, all of which .NET does on its own
(see Verification).

## What exists

1. **TOTP** (`TotpAuths/`): `TotpAuthEntity` per user, `TotpRecoveryCodeEntity` hanging off it,
   `ITotpAuthProcessor` with authorization and telemetry decorators, `ITotpProvider` for the TOTP
   math, all exposed through `IMfaService` (`EnableTotpAsync`, `ConfirmTotpAsync`,
   `DisableTotpAsync`, `RegenerateTotpRecoveryCodesAsync`, `GetTotpStatusAsync`).
2. **The sign in pause**: `AuthenticationService.SignInAsync` and `SignInVerifiedUserAsync` ask
   `IsTotpEnabledAsync`; when true they store an `MfaChallengeEntity` and return
   `MfaRequiredChallenge`. `VerifyMfaAsync` takes the challenge token and a code, counting failures
   against `MfaChallengeEntity.MAX_ATTEMPTS`.
3. **The platform rule**: `AuthenticationProvider` refuses a platform member entering an account
   without an enabled `TotpAuthEntity`, with `TwoFactorRequiredError`.
4. **Reauthentication**: `ReauthenticationProvider.VerifyTotpCodeAsync` guards registering,
   modifying and removing a password and revealing or compromising an account key. It returns
   `TotpRequiredError` when TOTP is on and no code was given, and passes when TOTP is off.
5. **Identity provider settings** are the precedent for settings a host needs before a feature
   works: from `SecurityOptions:IdentityProviders` without a platform account, from the platform's
   saved settings with one, and `IPlatformService.CountSoleSignInUsersAsync` warns before a change
   strands users.
6. **Protocol digests already use .NET directly**: `FederationClient` hashes the PKCE verifier with
   `SHA256.HashData` and validates identity provider tokens through `Microsoft.IdentityModel`, not
   through Corely.Security, whose providers work on keys IAM holds in its key stores.
7. **Web**: `TotpSection.razor` on the profile, `VerifyMfa.cshtml` for the sign in step,
   `PlatformSecuritySettings.razor` with a two factor section, and JS modules imported per component
   (`totp-qrcode.js`, `local-time.js`).

## Decisions

1. **A passkey is a second factor only.** Sign in still starts with a password or an identity
   provider.
2. **TOTP and passkeys coexist.** A user may have TOTP, any number of passkeys, or both.
3. **A preferred second factor** on the user, offered first at sign in, with a link to the other.
   Null until the user has both kinds.
4. **A passkey satisfies the platform member rule.** "Has TOTP enabled" becomes "has any second
   factor".
5. **Recovery codes belong to the user.** Issued when the user turns on their first second factor,
   kept while any remains, deleted with the last, accepted wherever a second factor is.
6. **Passkeys are created ready for passwordless sign in**, because a passkey cannot be changed once
   made: resident key `required`, a stable random WebAuthn user handle per user (never the id or the
   username), and the user verified flag stored at creation and on each use.
7. **The relying party is a security setting**, read like every other one: `SecurityOptions` without
   a platform account, the platform's saved settings with one. While it is empty, no passkey can be
   added and the profile offers none; existing passkeys keep counting as a second factor so nobody
   is silently dropped to one factor.
8. **ES256 and RS256 only.** Every platform authenticator and security key offers ES256. EdDSA would
   need a library, since .NET has no Ed25519.
9. **A browser tier is added**, `Corely.IAM.Web.E2ETests`, opt in like the provider matrix.

## Where everything goes

| Layer | What | Follows |
|---|---|---|
| Domain | `Passkeys/` with `Entities`, `Enums`, `Models` (and `Models/Extensions`), `Processors`, `Providers`, `Mappers`, `Validators` | `TotpAuths/` |
| Domain | `RecoveryCodes/` with the same folders, taking recovery codes out of `TotpAuths/` | `TotpAuths/` |
| Entity | `PasskeyEntity`: id, user id, credential id (unique index), public key (SubjectPublicKeyInfo), algorithm, sign count, name, user verified, transports, last used, `IHasCreatedUtc`. Cascade from `UserEntityConfiguration` like `BasicAuth` | `TotpAuthEntity` |
| Entity | `PasskeyChallengeEntity`: id, user id, purpose, challenge, the `MfaChallengeEntity` id for a sign in, expiry, used, `IHasCreatedUtc`. Cascade from the user | `MfaChallengeEntity` |
| Entity | `RecoveryCodeEntity`: id, user id, code hash, used. Cascade from the user | `TotpRecoveryCodeEntity` |
| Entity | `UserEntity` gains `WebAuthnUserHandle` (unique, set with the first passkey) and `PreferredSecondFactor` | |
| Enums | `PasskeyChallengePurpose` (`Register`, `SignIn`, `Reauthenticate`) in `Passkeys/Enums`; `SecondFactor` (`Totp`, `Passkey`) in `Users/Enums` | `AuthAction` in an `Enums` folder |
| Model | Public `Passkey` (id, name, created, last used, user verified) carrying `NAME_MAX_LENGTH` and the other limits; entity configuration and validators read them from it | Constants on the type they describe |
| Model | Public `PasskeyAttestation` and `PasskeyAssertion`: the browser's fields, base64url | `ConfirmTotpRequest` |
| Mapper | `PasskeyMapper` and `RecoveryCodeMapper` as `extension(T)` blocks: `PasskeyEntity.ToModel()`, `PasskeyAttestation.ToEntity(...)` | `Mappers` folder |
| Reading | `AuthenticatorData.Parse(ReadOnlySpan<byte>)` and `ClientData.Parse(...)` as internal records in `Passkeys/Models`, each tested directly | Seams for readings and conversions |
| Provider | `IWebAuthnProvider` in `Passkeys/Providers`: creation and request options, attestation and assertion checks | `ITotpProvider` |
| Processor | `IPasskeyProcessor`, every method taking the user id: start and complete registration, list, rename, remove, start and complete verification, has any. `PasskeyProcessorAuthorizationDecorator` (`IsAuthorizedForOwnUser`, verification passes through as `VerifyTotpOrRecoveryCodeAsync` does) and `PasskeyProcessorTelemetryDecorator` | `ITotpAuthProcessor` |
| Processor | `IRecoveryCodeProcessor`: issue, regenerate, verify, count, delete all, with both decorators | Split from `TotpAuthProcessor` |
| Provider | `ISecondFactorProvider` in `Security/Providers`: has any second factor, verify a code (TOTP, then recovery code), verify a passkey assertion. The one place that knows every second factor; the three call sites below call it | `IReauthenticationProvider` |
| Service | A passkey is a credential, so managing one goes on the four services as a password does; what only a second factor has stays on `IMfaService`. Each method in all of its service's decorators, with the self check (`IsNonSystemUserContext()`) wherever that service has an authorization decorator | `RegisterPasswordAsync`, `ModifyPasswordAsync`, `DeregisterBasicAuthAsync`, `EnableTotpAsync` |
| Results | One result record and public code enum per service method. Processor codes become service codes through `<Code>Extensions.To<ServiceCode>()` in `Models/Extensions` | Result codes rule |
| Visibility | Entities, processors, providers' implementations, mappers, validators, `AuthenticatorData`, `ClientData` internal; `PublicSurfaceTests` passes unchanged | Visibility rule |
| Data access | Repositories only, through Corely.DataAccess | Foundation rule |
| Time | `TimeProvider` for every expiry and last used | Time abstraction |

### Services

Managing a passkey, on the four services:

| Method | Audit | Does |
|---|---|---|
| `IRegistrationService.StartPasskeyRegistrationAsync()` | Create on `user` | Creation options JSON. `PasskeysNotConfiguredError` while the relying party is empty |
| `IRegistrationService.RegisterPasskeyAsync(RegisterPasskeyRequest)` | Create on `user` | Checks the attestation, stores the passkey under its name, issues recovery codes when it is the first second factor. Telemetry `logResult: false`, since the result can carry recovery codes |
| `IRetrievalService.ListPasskeysAsync()` | Read on `user` | The caller's passkeys |
| `IModificationService.ModifyPasskeyAsync(UpdatePasskeyRequest)` | Update on `user` | Renames one; returns `ModifyResult` |
| `IDeregistrationService.DeregisterPasskeyAsync(DeregisterPasskeyRequest)` | Delete on `user` | Requires a second factor (Reauthentication); the last passkey also clears the preference |

What only a second factor has, on `IMfaService`:

| Method | Audit | Does |
|---|---|---|
| `ModifyPreferredSecondFactorAsync(UpdatePreferredSecondFactorRequest)` | Update on `user` | Refused unless the user has both kinds |
| `GetSecondFactorStatusAsync()` | Read on `user` | TOTP on, passkey count, preferred, remaining recovery codes, whether passkeys can be added. Replaces `GetTotpStatusAsync` |
| `RegenerateRecoveryCodesAsync()` | Update on `user` | Replaces `RegenerateTotpRecoveryCodesAsync`. Telemetry `logResult: false` |
| `StartPasskeyReauthenticationAsync()` | Read on `user` | Request options for the checks in Reauthentication |

`CrossAccountCases` gets each new method as an exemption reading "Acts on the caller's own
credentials" or "Acts on the caller's own two factor", as the password and TOTP methods have;
`AuditDecoratorCoverageTests` passes because each is in its service's audit decorator.

**Passwordless later adds, and changes nothing here:** `StartPasskeySignInAsync` and
`SignInWithPasskeyAsync` on `IAuthenticationService`, beside `SignInAsync` and
`SignInWithApiKeyAsync`, using the same processor, provider, entities and user handle. Managing a
passkey already sits with the other credentials, so it does not move when a passkey becomes a way
to sign in.

### Sign in

1. `SignInAsync` and `SignInVerifiedUserAsync` ask `ISecondFactorProvider` instead of
   `IsTotpEnabledAsync`. `MfaRequiredChallenge` also returns the user's factors and the preferred
   one.
2. `IAuthenticationService.StartPasskeyMfaAsync(StartPasskeyMfaRequest)` takes the challenge token and
   returns request options limited to the user's passkeys, as `StartFederatedSignInAsync` starts a
   federated one.
3. `VerifyMfaRequest` carries either a code or a `PasskeyAssertion`; its validator requires exactly
   one. A failed assertion counts toward `MAX_ATTEMPTS` like a wrong code.
4. `AuthenticationProvider`'s platform rule asks `ISecondFactorProvider`.

### Reauthentication

1. `VerifyTotpCodeAsync` becomes `VerifySecondFactorAsync`, taking a code or an assertion, passing
   only when the user has no second factor.
2. The requests that carry `TotpCode` (`RegisterPasswordRequest`, `ModifyPasswordRequest`,
   `DeregisterBasicAuthRequest`, `RevealAccountKeyRequest` and the compromise request) carry
   `SecondFactorCode` and an optional `PasskeyAssertion`.
3. `TotpRequiredError` and `InvalidTotpCodeError` become `SecondFactorRequiredError` and
   `InvalidSecondFactorError` on every result that carries them, and in
   `ReauthenticationResultCodeExtensions`.

### Verification

`IWebAuthnProvider` checks, using only `System.Security.Cryptography` and `System.Text.Json`, as
`TotpProvider` and `FederationClient` do for their protocols. Corely.Security is not used and not
changed: its providers serve keys IAM holds in its key stores, and here the key is the
authenticator's, so routing the one `VerifyData` call through it would add a layer and no behavior.

1. **Registration.** The browser sends `getPublicKey()` (SubjectPublicKeyInfo),
   `getPublicKeyAlgorithm()`, `getAuthenticatorData()`, `getTransports()` and `clientDataJSON`, so
   no CBOR is read. Checked: client data type `webauthn.create`, the stored challenge, the origin;
   the RP ID hash; user present; the credential id in the authenticator data equals the one sent;
   the algorithm is ES256 or RS256 and the key imports. Attestation is `none`.
2. **Assertion.** Client data type `webauthn.get`, challenge, origin; RP ID hash; user present; the
   credential belongs to the user; the signature over the authenticator data and the client data's
   SHA-256 verifies (`ECDsa.VerifyData` with `DSASignatureFormat.Rfc3279DerSequence`, or
   `RSA.VerifyData` with PKCS#1 v1.5); a sign count that goes
   backwards (when either is nonzero) is refused.
3. **Origin**: `https://` and exactly the relying party id (no subdomains), and `http://localhost`
   while the relying party id is `localhost`.

### Settings

Two settings, each through every place a security setting touches:

| Setting | Default | Range | Configuration key |
|---|---|---|---|
| Passkey relying party id | empty | a host name, up to 253 characters | `SecurityOptions:PasskeyRelyingPartyId` |
| Passkey relying party name | empty; required with an id | up to 100 characters | `SecurityOptions:PasskeyRelyingPartyName` |

1. Fields and limit constants on `SecurityPolicy`, columns on `PlatformSecuritySettingsEntity` and
   its configuration, `PlatformSecuritySettingsMapper` both ways (`PlatformSecuritySettingsMapperTests`
   fails until it is), `SecurityOptions` and `ToSecurityPolicy`, `PlatformSetting` entries,
   `SecurityPolicy.ChangesTo`, and `SecurityPolicyValidator`.
2. Changing or clearing the relying party id makes every existing passkey unusable. `ChangesTo`
   marks it as weakening, and `IPlatformService.CountPasskeyOnlyUsersAsync()` (needs Read on
   `platform_security_settings`, as `CountSoleSignInUsersAsync`) gives the Security page the number
   of users whose only second factor is a passkey, shown before saving.
3. `TotpRecoveryCodeCount` becomes `RecoveryCodeCount` everywhere it appears: model, entity column,
   configuration key, `PlatformSetting`, the Security page.
4. `PlatformSecuritySettings.razor` shows both in the two factor section, and
   `SettingChangeExtensions` names them.

### Web

1. **`PasskeySection.razor`** in `Components/Shared`, beside `TotpSection`, on `Profile`: a
   `table-cards` table of passkeys with `cell-*` roles, add (asking for a name), rename, remove. A
   **`RecoveryCodesSection.razor`** takes recovery codes out of `TotpSection`. A preferred factor
   choice appears when the user has both.
2. **`passkey.js`**, imported by the components that need it like `totp-qrcode.js`, and loaded by
   `VerifyMfa.cshtml` like `email-verification.js`: wraps `navigator.credentials.create` and `.get`
   and converts between base64url and the browser's buffers.
3. **`VerifyMfa`**: a passkey button, first when preferred. Options come from a POST handler with the
   antiforgery token, keyed by the challenge token, never a GET; the assertion posts back the same
   way. `CrossSiteRequestTests` covers both.
4. **Reauthentication prompts** in the profile's password and account key modals offer the passkey
   when the user has one.
5. One passkey icon wherever passkeys are shown.

## Tests

| Tier | Cases |
|---|---|
| Unit | `PasskeyProcessorTests`, `PasskeyProcessorAuthorizationDecoratorTests`, `PasskeyProcessorTelemetryDecoratorTests`, the same three for recovery codes, mapper tests, `AuthenticatorDataTests`, `ClientDataTests`, `WebAuthnProviderTests` signing real attestations and assertions with ES256 and RS256 keys made in the test (wrong origin, wrong RP ID hash, wrong or used challenge, user not present, counter regression, another user's credential, unsupported algorithm), `SecondFactorProviderTests`, the sign in and reauthentication branches for each combination of factors, `SecurityPolicyValidator` and `ChangesTo` cases for the two settings |
| Integration | Passkey, challenge and recovery code entity configuration; unique credential id and user handle; cascade on deleting a user; the recovery code move and the setting rename on both providers through the provider matrix |
| Functional | `VerifyMfa` options and assertion handlers: a passkey assertion issues the session cookie; an unknown or used challenge token is refused; cross site requests change nothing |
| E2E | Chromium's virtual authenticator: add a passkey on the profile, sign out, sign in with password then passkey, remove it with a passkey check |

The E2E project uses `Microsoft.Playwright` (test only), creates the authenticator through
`WebAuthn.addVirtualAuthenticator` over a CDP session, and runs only when
`CORELY_RUN_BROWSER_TESTS` is `1`. CI gets a job that installs Chromium with
`playwright install --with-deps chromium` and sets it. Checked before planning: headless Chromium
created a resident ES256 passkey with user verification, signed an assertion with no credential list
(returning the user handle), and the DER signature verified against the `getPublicKey()` key.

## Docs

1. `Docs/mfa.md` rewritten for both factors and user level recovery codes; `Docs/platform.md` for the
   platform rule, the two settings and the rename; `Docs/result-codes.md`;
   `Docs/services/index.md` method counts and the `IMfaService` row; `registration.md`,
   `retrieval.md`, `modification.md` and `deregistration.md` for the passkey methods;
   `Docs/services/authentication-service.md` for `StartPasskeyMfaAsync`.
2. `Corely.IAM.Web/Docs/components/profile.md`, `authentication-flow.md`, `setup.md`.
3. The CLAUDE.md tier table, the E2E row ("deliberately none" no longer true) and its run command, in
   the change that adds the project.
4. A migration guide at the repository root for the renamed methods, result codes, request fields
   and configuration key.

## Releasing

The renames break the public API, so `Corely.IAM` and `Corely.IAM.Web` take a major version, the
migration CLI's major follows `Corely.IAM`'s, and both compiled models are regenerated. Migrations
come from `.\AddMigration.ps1`. Proven in DocsToData on a local build before tagging, since this
touches sign in and a migration.

## Out of scope

1. DevTools gets no passkey commands, since a terminal has no authenticator. `totp status` and
   `totp regenerate-codes` follow the renamed methods.
2. Expired `PasskeyChallenges` rows are left like expired `MfaChallenges` rows, which nothing purges
   today. Purging both is a separate idea.

## As built

1. **Second factor requests.** The requests carry `SecondFactorCode` and an optional
   `PasskeyAssertion`, and build an internal `SecondFactorProof` that `VerifySecondFactorAsync`
   takes. `VerifyMfaRequest` keeps its code first, so `new VerifyMfaRequest(token, code)` still
   compiles.
2. **Platform rule.** `AuthenticationProvider` checks the TOTP and passkey repositories itself, as it
   already read TOTP, rather than asking `ISecondFactorProvider`.
3. **Settings.** Both relying party settings default to empty, which means passkeys are off. `ChangesTo`
   marks changing or clearing an existing domain as weakening; adding one is not. The Security page
   gained a Passkeys area and a `TextSetting` component, and shows the passkey only user count from
   `CountPasskeyOnlyUsersAsync`.
4. **Recovery codes.** Still issued when TOTP setup starts, as before, but only when the user has no
   second factor yet. `RegenerateRecoveryCodesAsync` refuses a user with none
   (`NoSecondFactorError`).
5. **Credential ids** are capped at 256 bytes, so the unique index fits SQL Server's key size limit.
6. **Found while building.** Confirming an email by taking it back from a squatter removed only the
   squatter's TOTP; it now also removes passkeys and recovery codes and clears the user handle and the
   preference. TOTP setup results, which carry the secret and recovery codes, were written to trace
   logs; they no longer are, and neither are issued recovery codes or passkey options.
7. **Algorithm order.** `pubKeyCredParams` lists ES256 before RS256 explicitly; the enum's order put
   RS256 first.
8. **Browser tier.** `Corely.IAM.Web.E2ETests` hosts the WebApp on Kestrel over plain HTTP on
   `localhost` with a temporary SQLite file (one in memory connection cannot serve a browser's
   parallel requests), seeds a user with an account, and retries a first click until the Blazor
   circuit answers. `FakeAuthenticator` in the unit tests signs real ES256 and RS256 payloads and is
   linked into the integration and functional projects.
9. **Not proven.** Safari requires a recent user gesture for a passkey prompt; the Blazor sections
   start the prompt after a server round trip, which Chromium accepts. The `VerifyMfa` page calls the
   browser straight from the click.
10. **Adding a factor needs the existing one.** The security review found that a session alone could
    add a passkey, set up TOTP beside a passkey, or regenerate recovery codes, which would let a
    stolen session enroll its own factor. `StartPasskeyRegistrationRequest`, `EnableTotpRequest` and
    `RegenerateRecoveryCodesRequest` now carry `SecondFactorCode` and `PasskeyAssertion`, checked by
    `VerifySecondFactorAsync`; a user with no factor yet adds the first without one. A passkey's proof
    is checked at the start, before the browser creates anything, so a wrong code never leaves an
    orphan passkey on the device. The profile asks in `SecondFactorModal` when the action is taken.11. **Exact domain only.** A passkey response is accepted only from the relying party id itself, not
    its subdomains, so a page on another host of the same site cannot relay one.
