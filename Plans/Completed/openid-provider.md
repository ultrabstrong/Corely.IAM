# IAM as an OpenID Provider for native apps

**Status:** built as Corely.IAM 8.1.0, Corely.IAM.CompiledModel.MsSql and .MySql 8.1.0,
Corely.IAM.DataAccessMigrations.Cli 8.1.0 and Corely.IAM.Web 12.1.0. See "As built" at the end.

A mobile or desktop app signs a user in by opening the host's sign in page in the system browser.
When the user is done, the browser hands back to the app, which trades a one time code for its own
session. The pages, their bot check, two factor, passkeys and identity providers all apply, and the
app never sees a password.

That is the OAuth 2.0 authorization code flow with PKCE for native apps [S3], and with an ID token it
is OpenID Connect [S6]. This plan builds it as an OpenID Provider (OP) from the start, at the standard
endpoints with the standard wire format, so any certified client library (AppAuth on iOS and Android,
`expo-auth-session`, `flutter_appauth`) works from discovery alone.

It replaces the "Native app sign in through the browser" entry that was in `Plans/Feature-Ideas.md`,
and is the answer `DESIGN-DECISIONS.md` ("User sign in through the API") points to instead of a
password endpoint. Third party apps are designed in `Plans/Backburner/third-party-apps.md` and fit on
top of this without changing it (section H).

Every claim about a protocol cites a [source](#sources) as `[S#]`. A choice no source dictates is
marked **ours**. Section numbers are rechecked against the source when that part is built.

## A. Scope

1. **In:** public native clients the host registers in code, the authorization code grant with PKCE
   S256, the refresh token grant, ID tokens, discovery, a JSON Web Key Set, UserInfo, `prompt`,
   session lifetimes of their own for native apps, and a profile section listing where the user is
   signed in, apps and browsers alike, with revoke (L).
2. **Out:** third party apps (`Plans/Backburner/third-party-apps.md`), dynamic client registration,
   front and back channel logout, an end session endpoint and DPoP (hardening, in the backburner plan),
   pairwise subjects, the implicit and hybrid flows (removed by OAuth 2.1 [S2 §10.1]) and the password
   grant.
3. **A first party session holds the user's full permissions in its account**, as the browser's does.
   Nothing narrows it; narrowing is how third party sessions will differ.
4. **No new package dependency** in any shipped project. JWT signing, the key set and the discovery
   types come from the `Microsoft.IdentityModel` packages Corely.IAM already references, the sealed
   cookie from ASP.NET Core Data Protection, and PKCE and secrets from `System.Security.Cryptography`.
   The browser test tier adds one test only JavaScript client (J6).

## B. What exists, and what this builds on

1. **One place every sign in ends.** `PostAuthenticationFlowService.CompleteSignInAsync` sets the auth
   cookies and redirects to the return URL (or account selection) for password, two factor, email
   confirmation and identity provider sign in. Register redirects to the return URL itself.
2. **A local return URL survives every step** (`Corely.IAM.Web/Docs/authentication-flow.md`, "Return
   URLs"), checked with `AsLocalUrl()`.
3. **Sessions.** `AuthTokenEntity` (table `AuthTokens`) holds every session of a user or an API key:
   `DeviceId`, `SessionId`, `SessionStartedUtc`, the refresh hash, `AccountId` with no foreign key
   (purged by `AccountClosureProcessor.PurgeAccountDataAsync`). `SessionTokenProvider.IssueAsync`
   takes a `SessionTokenSubject` and writes the row and the JWT. Lifetimes come from
   `SecurityPolicy.RefreshExpiresUtc(sessionStartedUtc, now)` and `AccessTokenExpiresUtc`, the same
   reading for issue and renewal.
4. **Session JWTs** are signed with the user's own key, which is never published, under the fixed
   issuer `SessionTokenProvider.ISSUER`. Opaque to a client, which is right for an access token, and
   why the ID token needs a published key (D4).
5. **Keys.** `AsymmetricKeyEntity` is the versioned base of `AccountAsymmetricKeyEntity`;
   `IAccountKeyProcessor.GetJsonWebKeySetAsync` and `IKeyRotationProcessor` serve, rotate and mark
   account keys compromised; `AccountJsonWebKey` and `AccountJsonWebKeySet` are the public JWK shapes.
6. **Sealed browser state.** `FederatedSignInCookie` seals a record into a `__Host-` cookie with Data
   Protection, ten minutes, deleted when read.
7. **Bearer endpoints.** `MapIAMTokenEndpoints` (`/apikey`, `/renew`, `/signout`) refuses to map
   without `AcceptBearerTokens`, and answers in `ApiResponse`.
8. **The client half of the protocol** is already built for federated sign in (`FederationClient`:
   PKCE, `state`, nonce, ID token validation).

## C. The flow

Fixed paths, so the Razor page, the endpoints and discovery always agree **(ours)**:

| Path | What |
|---|---|
| `GET /oauth/authorize` | Razor Page `Pages/Authentication/Authorize`, `AppRoutes.Authorize` |
| `POST /oauth/authorize` | The confirm post on the same page |
| `POST /oauth/token` | Code and refresh grants |
| `GET /oauth/userinfo` | UserInfo, bearer token |
| `GET /oauth/jwks` | The issuer's key set |
| `GET /.well-known/openid-configuration` | Discovery |

1. **The app opens the system browser** at `/oauth/authorize?response_type=code&client_id=…&redirect_uri=…&code_challenge=…&code_challenge_method=S256&state=…&scope=openid profile email&nonce=…`.
   Embedded web views are not supported: native apps "MUST NOT use embedded user-agents" [S3 §8.12],
   and passkeys and identity providers refuse them anyway.
2. **Checked before anything is shown.** An unknown `client_id`, or a `redirect_uri` that is not an
   exact match for one registered to it, renders an error and never redirects, since the redirect URI
   itself is untrusted [S1 §4.1.2.1]. Anything else wrong (missing PKCE, a method other than S256, an
   unknown scope, `response_type` other than `code`, `prompt=consent`) redirects back with `error=`
   and `state` [S1 §4.1.2.1]. PKCE is required for every client [S2 §4.1.1, S3 §8.1].
3. **The request is sealed** into `__Host-oauth_authorize` by `OAuthAuthorizeCookie` (beside
   `FederatedSignInCookie`, same options, ten minutes), holding an `OAuthAuthorizeState` record and
   the time it was sealed.
4. **Signed out:** redirect to `/signin?returnUrl=/oauth/authorize` (`/register?…` for
   `prompt=create` [S10]). The return URL is a local path, so the existing machinery (B1, B2) brings
   the user back through password, passkey, identity provider, two factor, email confirmation and
   account selection with **no change to any sign in page** **(ours)**. The full request stays in the
   cookie, never in the URL.
5. **Signed in, back at `/oauth/authorize` with no query:** the page reads the cookie. With no current
   account it redirects to `/select-account?returnUrl=/oauth/authorize`, which is also what
   `prompt=select_account` does up front.
6. **Confirm or not.** If the browser session started after the request was sealed, the user just
   proved who they are in this flow, and the code is issued at once. Otherwise the page asks
   "Continue to {app name} as {user}, in {account}?" with "Not you?" (a post that signs this browser
   out and goes back to C4) and "Switch account". The code is never issued on a GET from another app: CLAUDE.md's cross site GET
   rule, and RFC 8252's advice not to process a request automatically when the client's identity
   cannot be assured [S3 §8.6], which is the case for a private use scheme any app can claim. The
   confirm is a post with antiforgery.
7. **The code** (`IOpenIdProviderService.IssueOAuthAuthorizationCodeAsync`, I3): 32 random bytes, stored
   as a hash, single use, 60 seconds **(ours)**, bound to the client, redirect URI, PKCE challenge,
   nonce, scopes, user, account and the browser session's start (for `auth_time`). The cookie is
   deleted and the browser goes to `redirect_uri?code=…&state=…&iss=…`, `iss` per RFC 9207 [S9].
   **Never by an HTTP redirect.** Every host ships `form-action 'self'`, and browsers apply
   `form-action` to every redirect after a form submission, so a sign in post, then `/oauth/authorize`,
   then `com.example.app:/…` is blocked at the last hop. The page answers 200 with "Returning you to
   {app name}", whose static `_content/Corely.IAM.Web/js/oauth-return.js` navigates to the URI in a
   `data-` attribute (script navigation is not a form action), with an "Open {app name}" link as the
   fallback without script. The same page serves the confirm post and the skipped confirm, so there is
   one way the code leaves **(ours)**.
8. **Redeeming it** at `POST /oauth/token` (form encoded: `grant_type=authorization_code`, `code`,
   `redirect_uri`, `client_id`, `code_verifier`). The code must exist unredeemed and unexpired, for that
   client and redirect URI, and the verifier's S256 must match [S4 §4.6]. A second redemption fails
   and revokes the session the first created [S1 §4.1.2, S2 §4.1.3]. Single use is enforced by the
   database, not by reading first: the processor claims the row with one conditional
   `ExecuteUpdateAsync` (`RedeemedUtc` set where it is still null), as `ClaimRenewalAsync` claims a
   refresh token, and only the caller whose update touched a row goes on.
9. **The answer** is the standard token response [S1 §5.1]: `access_token` (an IAM session JWT),
   `token_type` `Bearer`, `expires_in`, `refresh_token`, `id_token` when `openid` was asked for, and
   `scope`, with `Cache-Control: no-store` [S1 §5.1]. The session is new: its own device id, the app's
   `OAuthClientId`, the native lifetimes (E).
   Errors are RFC 6749's JSON [S1 §5.2], never `ApiResponse`, so `/oauth` must not sit under the prefix
   given to `UseIAMApiResponses`; the docs say so.
10. **Renewal** is `grant_type=refresh_token` at the same endpoint, over the existing
    `IAuthenticationService.RenewAuthTokenAsync`. No new ID token on renewal **(ours)**; OpenID allows
    either [S6 §12.2]. `AlreadyRenewed` answers `invalid_grant` (risk G3).
11. **From then on** the app sends `Authorization: Bearer` to the host's API as an API key caller does,
    and signs out with the existing `POST {prefix}/signout`.

### Redirect URIs

All three kinds RFC 8252 defines, each matched exactly as registered [S2 §2.3.1]:

| Kind | Example | Notes |
|---|---|---|
| Claimed https (universal links, app links) | `https://app.example.com/oauth/callback` | Preferred: the OS proves which app owns it [S3 §7.2] |
| Private use scheme | `com.example.app:/oauth/callback` | Reverse domain name required [S3 §7.1]; any app can claim it, hence C6 |
| Loopback, desktop apps | `http://127.0.0.1/callback` | Any port, since the app picks one at runtime [S3 §7.3]; `localhost` is refused [S3 §8.3] |

The matching rule is one reading, `OAuthNativeClient.Accepts(redirectUri)`, unit tested.

## D. OpenID Connect

1. **Issuer** is the host's public origin, `IAMOptions.OpenIdIssuer`, a registration (fixed in code:
   changing it breaks every client). Core writes the ID token, so it lives in core options, not the
   Web's.
   Never derived from the request's host header, which a caller controls **(ours)**.
   `MapIAMOpenIdEndpoints` refuses to map without it, and without `AcceptBearerTokens`.
2. **Discovery** [S7 §4]: `issuer`, the endpoints of C, `response_types_supported` `["code"]`,
   `grant_types_supported` `["authorization_code", "refresh_token"]`,
   `code_challenge_methods_supported` `["S256"]`, `subject_types_supported` `["public"]`,
   `id_token_signing_alg_values_supported` from the current issuer key, `scopes_supported`
   `["openid", "profile", "email", "offline_access"]`, `claims_supported`,
   `token_endpoint_auth_methods_supported` `["none"]`, `prompt_values_supported`
   `["none", "login", "select_account", "create"]` and `authorization_response_iss_parameter_supported`
   `true`. Built from the `OpenIdConnectConfiguration` type Corely.IAM already references.
3. **ID token** [S6 §2]: `iss`, `sub` (the user's id), `aud` (the client id), `exp` (the access
   token's lifetime), `iat`, `auth_time`, `nonce` when sent, and for the scopes `preferred_username`,
   `email` and `email_verified`. No account claims: the account belongs to the session, not to who
   the person is. No `amr`: IAM does not record how a session was authenticated, and recording it is
   not worth a column here **(ours)**.
4. **The issuer key** signs ID tokens. One IAM wide key, `IssuerAsymmetricKeyEntity` (I2), versioned
   and markable compromised like account keys, encrypted with the system key, created on first use.
   Every trusted version is listed at `/oauth/jwks`, as the account key set does, with `kid`
   `issuer-sig-{version}`.
5. **UserInfo** [S6 §5.3] returns the same identity claims for the bearer token's user.
6. **`prompt`**: `login` forces a fresh sign in. The sealed state records it, the confirm is never
   skipped for a session older than the request, and the page offers only "Sign in again", a post
   that signs this browser out and goes to C4; nothing is signed out on the GET, under the cross site
   GET rule.
   `select_account` forces account selection, `create` opens sign up [S10], and `none` answers
   `login_required`, `account_selection_required` or `interaction_required` without showing anything
   [S6 §3.1.2.6]. `consent` is refused with `invalid_request` until there is a consent step.
7. **`offline_access`** is accepted and changes nothing: a native app always gets a refresh token
   **(ours)**. The third party plan gives it meaning.

## E. Native session settings

Two security settings on `SecurityPolicy`, so they come from `SecurityOptions` while the host has no
platform account and from the platform's security settings when it has one, never both. They apply to
every session whose `OAuthClientId` is set; browser and API key sessions keep the existing settings.

| Setting | Default | Range | Configuration key |
|---------|---------|-------|-------------------|
| Native app session lifetime | 7776000 seconds (90 days) | 3600 to 31536000 (365 days) | `SecurityOptions:NativeSessionTtlSeconds` |
| Native app idle timeout | 2592000 seconds (30 days) | 300 to 7776000 (90 days) | `SecurityOptions:NativeSessionIdleTimeoutSeconds` |

1. **Why these defaults:** best practice for native apps is a long sliding session over rotated
   refresh tokens with reuse detection, which IAM already does. Someone who opens the app at least
   monthly stays signed in, and everyone signs in again at least every 90 days. The lifetime's maximum
   is a year, for hosts that want an app to stay signed in, while still forcing a fresh sign in
   eventually **(ours)**.
2. **Constants** on `SecurityPolicy`: `NATIVE_SESSION_TTL_SECONDS_DEFAULT`, `_MIN`, `_MAX` and
   `NATIVE_SESSION_IDLE_TIMEOUT_SECONDS_DEFAULT`, `_MIN`, `_MAX`. The minimums and the idle maximum
   read the existing `AUTH_SESSION_*` constants rather than repeating them.
3. **Validation** in `SecurityPolicyValidator`: both ranges, the idle timeout no longer than the
   lifetime, and the sign in token lifetime no longer than either native value.
4. **Every place a setting goes:** `SecurityOptions`, `SecurityPolicy`, `ConfiguredSecurityPolicy`,
   `PlatformSecuritySettingsEntity` and its configuration, `PlatformSecuritySettingsMapper` (its test
   fails until the entity has them), `PlatformSetting` and the change audit, the platform Security
   page, bootstrap's copy from configuration, and `Docs/platform.md`'s settings table.
5. **The one reading:** `SecurityPolicy.RefreshExpiresUtc(sessionStartedUtc, now, isNativeSession)`.
   `SessionTokenProvider` passes `subject.OAuthClientId is not null` on issue and the token row's `OAuthClientId`
   on renewal, so both paths take the same values.

## F. Decisions

1. **Clients are fixed in code** on `IAMWebOptions.OAuthNativeClients`. A registration is fixed under the
   settings rule, and third party clients are data, not settings.
2. **The issuer key** is IAM wide and stored (D4). It rotates through `IModificationService` (system
   context, or a platform member with Update on `platform_security_settings`), from the migration CLI
   and from a button on the platform Security page.
3. **Hand written, not OpenIddict.** OpenIddict's stores would be a second way to reach the data beside
   Corely.DataAccess, and its tokens are its own rather than IAM sessions. The subset is small and half
   built on the client side already (B8).
4. **One release**, OAuth and OpenID Connect together, since the ID token and discovery are what let a
   client configure itself.
5. **Native sessions get their own lifetimes** (E).
6. **Signing out in the app ends only the app's session.** The browser stays signed in, and the next
   sign in shows C6's confirm with "Not you?". The docs tell app authors that an ephemeral browser
   session (`prefersEphemeralWebBrowserSession` on iOS) keeps no browser session at all, for apps that
   want that.
7. **The browser test uses a real client library** (J6), a test only dependency.

## G. Risks

1. **CSP and the hand back.** Designed out (C7): the code leaves through a page and a static script, not
   a redirect, so `form-action 'self'` never sees the app's URI. Residual risk: a host whose CSP
   forbids `'self'` scripts falls back to the link. The browser tier runs under the WebApp's real CSP.
2. **`iss` in the response.** Some client libraries ignore an unexpected `iss`, some validate it.
   Harmless either way; the browser tier confirms it.
3. **`invalid_grant` on a renewal race.** An app renewing from two places at once gets `invalid_grant`
   for the loser where the API answers `AlreadyRenewed`. Client libraries serialize renewal, so this
   should not show; if it does, the grace period is the fix, not a new error.
4. **Two instances creating the first issuer key at once.** A unique index on `(KeyUsedFor, Version)`
   makes the second insert fail; it reads the first's key and goes on.

## H. Built now so third party apps fit later

Each is small here and would be a breaking change once clients exist.

1. **One client lookup.** The authorize page and the token endpoint find a client through an internal
   `IOAuthClientProvider` in `Corely.IAM.Web/Security`, whose only source is
   `IAMWebOptions.OAuthNativeClients`. The third party plan adds a stored source behind it.
2. **The session knows its app.** `AuthTokenEntity.OAuthClientId`, and a `client_id` claim in the access
   token [S12 §2.2] (`SessionTokenProvider.CLIENT_ID_CLAIM`). The signed in devices list (L) shows the
   app's name, and a host's rate limiter can partition by it.
3. **Unknown scopes are refused** with `invalid_scope`, never ignored, so a scope added later means the
   same thing to every client.
4. **The confirm page is one Razor Page** with room for a scope list and the account picker, which is
   what a consent page needs.

## I. Where everything lives

### I1. Authorization codes (`Corely.IAM/OAuthAuthorizationCodes`, a new domain)

| File | Shape |
|---|---|
| `Entities/OAuthAuthorizationCodeEntity.cs` | `Id`, `UserId`, `AccountId`, `OAuthClientId`, `RedirectUri`, `CodeHash`, `CodeChallenge`, `Scope`, `Nonce`, `Device` (L1), `AuthenticatedUtc`, `ExpiresUtc`, `RedeemedUtc`, `AuthTokenId` (the session it created, for reuse revocation), `CreatedUtc`. Constants `CODE_SECRET_LENGTH = 32`, `CODE_TTL_SECONDS = 60`, `CODE_HASH_MAX_LENGTH`. `IHasCreatedUtc`, `IAccountOwnedEntity` |
| `Entities/OAuthAuthorizationCodeEntityConfiguration.cs` | Table `OAuthAuthorizationCodes`. Foreign key to `Users`, cascade. `AccountId` has none, like `AuthTokens`. Indexes on `CodeHash` (unique) and `ExpiresUtc` |
| `Models/IssueOAuthAuthorizationCodeRequest.cs` | Public: `OAuthClientId`, `RedirectUri`, `CodeChallenge`, `Scopes`, `Nonce`. Field limits `CLIENT_ID_MAX_LENGTH`, `REDIRECT_URI_MAX_LENGTH`, `NONCE_MAX_LENGTH`, `SCOPE_MAX_LENGTH` live here; the entity configuration and `AuthTokenEntity.OAuthClientId` read them |
| `Models/IssueOAuthAuthorizationCodeResult.cs`, `Models/RedeemOAuthAuthorizationCodeRequest.cs`, `Models/RedeemOAuthAuthorizationCodeResult.cs` | Public. The redeem result carries the pair, `AccessTokenExpiresUtc` and `IdToken` |
| `Models/IssueOAuthAuthorizationCodeResultCode.cs`, `Models/RedeemOAuthAuthorizationCodeResultCode.cs` | Public, since the service results carry them |
| `Mappers/OAuthAuthorizationCodeMapper.cs` | `IssueOAuthAuthorizationCodeRequest.ToEntity(...)` |
| `Validators/IssueOAuthAuthorizationCodeRequestValidator.cs` | Lengths from the request model, challenge is 43 base64url characters [S4 §4.2] |
| `Processors/IOAuthAuthorizationCodeProcessor.cs`, `OAuthAuthorizationCodeProcessor.cs` | `IssueAsync`, scoped with `AccountScope` to the caller's current account; `RedeemAsync`, which finds the row by its code hash and then proves the user still belongs to the row's account |
| `Processors/OAuthAuthorizationCodeProcessorAuthorizationDecorator.cs` | Issue: a signed in user acting for themselves (`IsNonSystemUserContext`) in their current account. Redeem: no context, as API key sign in |
| `Processors/OAuthAuthorizationCodeProcessorTelemetryDecorator.cs` | `logResult: false` on both: they carry a code or tokens |

Expired and redeemed rows are deleted by `DeleteExpiredAuthTokensAsync`, and an account's rows by
`AccountClosureProcessor.PurgeAccountDataAsync` (the account deletion rule; `AccountDeletionCoverageTests`
proves it).

### I2. The issuer key (`Corely.IAM/Security`)

| File | Shape |
|---|---|
| `Entities/IssuerAsymmetricKeyEntity.cs` | `AsymmetricKeyEntity` plus `Id`, `CompromisedUtc` |
| `Entities/IssuerAsymmetricKeyEntityConfiguration.cs` | Table `IssuerAsymmetricKeys`, unique `(KeyUsedFor, Version)` |
| `Processors/IIssuerKeyProcessor.cs`, `IssuerKeyProcessor.cs` | `GetSigningKeyAsync` (creates version 1 when there is none), `GetJsonWebKeySetAsync`, `RotateAsync`, `MarkCompromisedAsync`, with authorization and telemetry decorators |
| `Providers/IdTokenProvider.cs` | Writes the ID token from the redeemed code and the user, signed with the issuer key |
| `Models/AccountJsonWebKey.cs` | Gains `IssuerKeyIdFor(version)`. The key set reuses `AccountJsonWebKey` and `AccountJsonWebKeySet`, whose shape is the JWK's; renaming them would break every host for a name **(ours)** |

### I3. Services (`Corely.IAM/Services`)

1. **`IOpenIdProviderService`**, new, like `IFederatedSignInService`:
   `IssueOAuthAuthorizationCodeAsync(IssueOAuthAuthorizationCodeRequest)`,
   `RedeemOAuthAuthorizationCodeAsync(RedeemOAuthAuthorizationCodeRequest)`, `GetUserInfoAsync()` and
   `GetIssuerJsonWebKeySetAsync()`. With `OpenIdProviderServiceTelemetryDecorator`,
   `OpenIdProviderServiceAuditDecorator` (`AuditDecoratorCoverageTests` requires it) and
   `OpenIdProviderServiceAuthorizationDecorator`, registered in `ServiceRegistrationExtensions.cs` in
   the documented order.
2. **`IModificationService`** gains `RotateIssuerKeyAsync()` and
   `MarkIssuerKeyCompromisedAsync(int version)`, in all its decorators.
3. **Sessions:** `AuthTokenEntity.OAuthClientId` (nullable), `SessionTokenSubject.OAuthClientId`,
   `SessionTokenClaims.OAuthClientId`, and `UserSession` shows it (L1).
4. **`IAMOptions.OpenIdIssuer`** (D1).
5. **`CrossAccountCoverageTests`** gets a case for issue (a code for an account the user is not in is
   refused) and a reasoned exemption for redeem, user info and the key set, which act on no account id
   from outside.

### I4. Web (`Corely.IAM.Web`)

| File | Shape |
|---|---|
| `Options/OAuthNativeClient.cs` | Public record: `ClientId`, `Name`, `RedirectUris`, and `Accepts(redirectUri)` |
| `Options/IAMWebOptions.cs` | `OAuthNativeClients`, validated at startup (unique ids, redirect URIs of the three kinds) |
| `Security/IOAuthClientProvider.cs`, `OAuthClientProvider.cs` | Internal; finds a client by id (H1) |
| `Security/OAuthAuthorizeRequest.cs` | Internal record parsed from the query, with `Failure` reading which C2 refusal applies and whether it may redirect. The whole of C2 in one seam, unit tested |
| `Security/OAuthAuthorizeCookie.cs`, `OAuthAuthorizeState.cs` | Internal, as `FederatedSignInCookie` and `FederatedSignInState`. `OAuthAuthorizeState.NeedsConfirmation(sessionStartedUtc)` is C6's rule, unit tested |
| `Security/HttpRequestOriginProvider.cs`, `UserAgent.cs` | L1 |
| `Extensions/SessionDeviceExtensions.cs` | L1.7 |
| `Endpoints/OpenIdDiscoveryDocument.cs` | Internal; `For(issuer, signingAlgorithms)` builds D2's document, unit tested so the endpoint only serves it |
| `wwwroot/js/oauth-return.js` | C7's navigation; the page shows the link without it |
| `Pages/Authentication/Authorize.cshtml(.cs)` | The confirm and return page, `_AuthLayout`. `AppRoutes.Authorize = "/oauth/authorize"`, which `HostOwnedPathsTests.AppRoutes_NamesOnlyTheAuthenticationEndpoints` must list |
| `Extensions/IamWebEndpointExtensions.cs` | `MapIAMOpenIdEndpoints()`: token, user info, key set and discovery, tag `IAM OpenID` |
| `Endpoints/TokenResponse.cs`, `TokenErrorResponse.cs` | The RFC 6749 shapes, snake case |
| `Extensions/RedeemOAuthAuthorizationCodeResultExtensions.cs` | Result code to OAuth error and status, one seam, tested |

`Corely.IAM.WebApp` registers a test client with a loopback redirect, so the flow runs locally and in
the browser tier.

### I5. Data and the migration CLI

1. One migration, `AddOpenIdProvider`, created in stage 1 of M and regenerated as later stages add to it, through `.\AddMigration.ps1` for both providers: the two new
   tables, `AuthTokens.OAuthClientId`, `Device` and `IpAddress`, and the three settings
   columns on `PlatformSecuritySettings` (E and L1). The
   compiled models move with it.
2. `corely-iam-db issuer-key rotate` in `Commands/IssuerKey.cs` and `Commands/IssuerKeyCommands/Rotate.cs`,
   beside `platform bootstrap`.

## J. Tests

Each case sits at the first tier that can prove it (CLAUDE.md, "Where does a new test go?"), and a
higher tier asserts only the seam it owns: functional tests check that the pipeline surfaced a
decision, never the decision's logic, which the unit tier already proved.

### J1. Unit, `Corely.IAM.UnitTests`

Every new processor and service gets the CLAUDE.md set: the class, its authorization decorator, its
telemetry decorator, and for services the audit decorator, each in its own test class.

| Test class | Proves |
|---|---|
| `OAuthAuthorizationCodes/Processors/OAuthAuthorizationCodeProcessorTests` | Issue stores a hash, never the code, with every binding and a 60 second expiry on the controlled clock. Redeem refuses, each with its own result code: an unknown code, an expired one, a redeemed one, another client's, another redirect URI, a wrong verifier, a verifier for another challenge, and a code whose user was deleted or whose account the user has left since. A second redeem revokes the first session. Every lookup is account scoped |
| `…/OAuthAuthorizationCodeProcessorAuthorizationDecoratorTests` | Issue refused for system context, an API key, no user and no current account; redeem passes with no context |
| `…/OAuthAuthorizationCodeProcessorTelemetryDecoratorTests` | Neither result is logged |
| `…/Mappers/OAuthAuthorizationCodeMapperTests`, `…/Validators/IssueOAuthAuthorizationCodeRequestValidatorTests` | The mapping; each limit at its boundary, and a challenge that is not 43 base64url characters |
| `Security/Processors/IssuerKeyProcessorTests` and its two decorator tests | Version 1 created on first use and reused after; rotation adds a version and signs with it; a compromised version leaves the key set and signs nothing; the key set lists every trusted version newest first, with `issuer-sig-{version}` ids |
| `Security/Providers/IdTokenProviderTests` | Each claim per scope; `nonce` only when sent; `auth_time` from the browser session; no account claim; the token verifies against the key set the processor returns, using `Microsoft.IdentityModel` as a client would |
| `Security/Providers/SessionTokenProviderTests` (new: today it is reached only through `AuthenticationProviderTests`) | The `client_id` claim and `OAuthClientId` column; native lifetimes chosen for a client session and browser ones otherwise; the device from the subject on a new session and from the replaced row on renewal and on an account switch; the IP always fresh; no IP with the setting off; an invalid device stored as null |
| `Security/Models/SessionDeviceTests`, `Security/Validators/SessionDeviceValidatorTests` | Round trip, unknown properties ignored, missing ones null, unreadable JSON null, the stored length bound; each field's limit |
| `Platform/Models/SecurityPolicyTests` (additions) | `RefreshExpiresUtc` for native and browser sessions, idle against lifetime, on the controlled clock |
| `Platform/Validators/SecurityPolicyValidatorTests`, `Platform/Mappers/PlatformSecuritySettingsMapperTests` (additions) | Both native ranges and their cross rules, and `RecordSessionIpAddress`; the mapper test fails until the entity has all three |
| `Services/OpenIdProviderServiceTests` and its audit, authorization and telemetry decorator tests | Each method's result code conversion; the audit entry for issue and redeem, refusals included; telemetry hides codes and tokens |
| `Services/ModificationService…Tests` (additions) | Rotating and marking the issuer key: allowed for system context and a platform member with Update on `platform_security_settings`, refused otherwise, audited always |
| `Security/Processors/AuthenticationProviderTests` (additions) | `ListUserSessionsAsync` fills `OAuthClientId`, `StartedUtc`, `Device` and `IpAddress` |
| Coverage tests, unchanged code | `AuditDecoratorCoverageTests` (the new service has its audit decorator), `PublicSurfaceTests` (`SessionDevice`, `RequestOrigin`, `IRequestOriginProvider` and the request and result models reachable; entities, processors, the mapper and validators internal) |

### J2. Unit, `Corely.IAM.Web.UnitTests`

| Test class | Proves |
|---|---|
| `Security/OAuthAuthorizeRequestTests` | Every C2 refusal: unknown client and mismatched redirect URI refuse without redirecting; missing or non S256 PKCE, unknown scope, `response_type` other than `code`, `prompt=consent` and a malformed `prompt` redirect with the right `error` and the `state` echoed |
| `Options/OAuthNativeClientTests` | `Accepts` for the three kinds: exact match, any loopback port for `127.0.0.1` and `[::1]` only, `localhost` refused, a path or query differing by one character refused, a private use scheme without a dot refused at registration |
| `Security/OAuthAuthorizeCookieTests`, `OAuthAuthorizeStateTests` | Tampered, expired and missing cookies read as none; `NeedsConfirmation` true for a session older than the request, false for one started after |
| `Security/UserAgentTests` | A table of real headers (each browser on each system, an iPad that reports macOS, a bot, an empty header) to the expected device |
| `Security/HttpRequestOriginProviderTests` | Remote address and user agent from a `DefaultHttpContext`; nulls with no request |
| `Extensions/SessionDeviceExtensionsTests`, `RedeemOAuthAuthorizationCodeResultExtensionsTests` | The wording for each device shape; each result code to its OAuth error and status |
| `Endpoints/OpenIdDiscoveryDocumentTests` | Every D2 field, and the endpoints built from the issuer |
| `Components/SessionsSectionTests` (bUnit) | Rows with the app name above the device, the IP column hidden with the setting off, the "This device" badge, both confirms, revoking the current session |
| Coverage tests, updated | `HostOwnedPathsTests` lists `Authorize`; `PublicSurfaceTests` reaches `OAuthNativeClient` through `IAMWebOptions` |

### J3. Integration, `Corely.IAM.IntegrationTests` (SQLite)

Only what EF and a real database can prove.

1. **Single use under a race.** Two redemptions of one code at once: exactly one gets a session (the
   conditional update of C8). SQLite serializes writes, so this proves the update's shape; J4 proves it
   under each real provider's locking, as `ParallelRenewalsOfOneToken_LetExactlyOneWin` does for
   refresh.
2. **The first issuer key under a race.** Two first uses at once leave one version 1 (G4).
3. **The new rows' lifecycle.** Codes cascade with their user; `AccountDeletionCoverageTests` passes
   because `PurgeAccountDataAsync` removes an account's codes; expired and redeemed codes go with
   `DeleteExpiredAuthTokensAsync`.
4. **Columns.** `AuthTokens.OAuthClientId`, `Device` at full length and `IpAddress` (a full IPv6 form)
   round trip; the three platform settings round trip.
5. **`CrossAccountCoverageTests`:** the case for issue (an account the user does not belong to is
   refused like a missing one) and the reasoned exemptions for redeem, user info and the key set.

### J4. Provider matrix, `ProviderMatrixTestsBase` (containers, opt in)

`MigrationsApplyCleanly` and `NoPendingMigrationsRemain` cover the migration on SQL Server and MySQL
with no change. Added: `OAuthCodeRedemption_LetsExactlyOneWin` and
`IssuerKeyFirstUse_LetsExactlyOneWin` (the two races, since locking differs by provider), and
`PlatformSecuritySettingsRoundTrip` extended to the three settings.

### J5. Functional, `Corely.IAM.Web.FunctionalTests` (a new `OAuth` folder)

| Test class | Proves |
|---|---|
| `AuthorizeFlowTests` | Signed out, `/oauth/authorize` lands on `/signin` with the local return URL and the sealed cookie, and after sign in, two factor, email confirmation or account selection lands back and hands the code out on the return page; `prompt=create` lands on `/register`; `prompt=select_account` takes its detour and `prompt=login` shows "Sign in again" even to a signed in browser, signing out only on the post; `prompt=none` answers with an error redirect; the confirm is skipped after a fresh sign in and shown otherwise, on the controlled clock; a refusal that may not redirect renders an error page with a 400 |
| `AuthorizeReturnTests` | The code reaches the app through the page and its `data-` attribute, never a `Location` header, and the page's script loads under the WebApp's CSP |
| `CrossSiteRequestTests` (addition) | A cross site GET of `/oauth/authorize` while signed in issues no code and shows the confirm; the confirm post needs antiforgery |
| `TokenEndpointTests` | Form encoding only; `Cache-Control: no-store`; the RFC 6749 body on success and on each error with its status; never `ApiResponse`, even under a host using `UseIAMApiResponses("/api")`; the refresh grant; a redeemed session's token works as a bearer on the host's API |
| `UserInfoEndpointTests`, `OpenIdJwksEndpointTests`, `DiscoveryEndpointTests` | Served at their paths with the right content types; user info needs a bearer token and answers `WWW-Authenticate`; the key set verifies an ID token the token endpoint issued |
| `OpenIdEndpointMappingTests` | `MapIAMOpenIdEndpoints` refuses to map without `AcceptBearerTokens` or `OpenIdIssuer`, and `OAuthNativeClients` validation stops a host with a bad registration at startup |
| `SessionRecordingTests` | A sign in through the pipeline stores the client's device and address; behind the forwarded headers middleware the forwarded address; a redeemed code carries the authorize request's device, not the token request's |

### J6. Browser, `Corely.IAM.Web.E2ETests` (opt in)

`OpenIdProviderBrowserTests`: a page served by the E2E host runs `oidc-client-ts`, vendored at a
pinned version into the E2E project only, configured from discovery alone with a loopback redirect. It
signs in through the real pages, receives the code through the return page under the WebApp's real
CSP, redeems it, calls user info, renews, and signs out. That proves G1 and G2 in a real browser and
proves an off the shelf client works. Nothing a lower tier proved is asserted again.

### J7. Running it

`.\RebuildAndTest.ps1` for the default tiers. The container tier with
`$env:CORELY_RUN_CONTAINER_TESTS = "1"` and the browser tier with `$env:CORELY_RUN_BROWSER_TESTS = "1"`,
one project at a time, before the release. No tier is added, so CLAUDE.md's run commands stay as they
are. Then the consumer proof (K3), since this touches sessions and tokens.

## K. Docs and releasing

1. A new `Corely.IAM.Web/Docs/openid-provider.md`: registering a client, the endpoints, keeping
   `/oauth` out of `UseIAMApiResponses`, CSP, and the app's half with AppAuth. Updates to
   `authentication-flow.md`, `bearer-api.md`, `Corely.IAM/Docs/authentication.md`, `key-management.md`
   for the issuer key, `platform.md` for the settings, `result-codes.md`, and the migration CLI's docs.
2. **One version change per package for all of this work**, at the owner's request: Corely.IAM,
   Corely.IAM.Web, the migration CLI and the compiled models each move once, a minor version if
   everything is additive, and nothing is released part way. The build goes in stages (M), but a
   package bumped in an earlier stage is not bumped again in a later one.
3. Proved in a consumer before tagging, since it touches sessions and tokens: DocsToData's tests on a
   local build, for regressions. IAM's side is proven by J without a native app.
4. **The plan ends in `Plans/Completed/`.** The commit that lands the finished work moves this file
   there in the same commit, with a status line naming the released versions and an "As built"
   section, and updates `DESIGN-DECISIONS.md`'s link to it.

## M. Build order

Stages inside this one plan and one release, each leaving the build and every tier green:

1. **L, where you're signed in:** `SessionDevice`, `IRequestOriginProvider`, the device and IP columns,
   `RecordSessionIpAddress`, and `SessionsSection`. Independent of OAuth, so it is first. Its rows show
   no app name until stage 3.
2. **Core:** `OAuthAuthorizationCodes`, the issuer key, `IOpenIdProviderService`, `AuthTokens.OAuthClientId`,
   the native session settings (E). The migration stage 1 created is removed and added again with
   these, never stacked, so the release carries a single `AddOpenIdProvider`.
3. **Web:** the authorize page and its return, the endpoints, discovery, client registration, and the
   app name in `SessionsSection`.
4. **Browser tier, docs, the migration CLI command, and the version bumps**, then the consumer proof
   and the release.

## L. Where you're signed in

The core already lists and revokes the current user's sessions
(`IAuthenticationService.ListSessionsAsync`, `RevokeSessionAsync`, `RevokeOtherSessionsAsync`,
`Plans/Completed/session-management-surface.md`), but nothing in Corely.IAM.Web shows them. Once an app
holds a session for months, the user needs to see it and end it from the browser, so this plan adds
the page section that was missing.

1. **`UserSession`** gains `OAuthClientId`, `StartedUtc` (the session's `SessionStartedUtc`),
   `Device` (L1) and `IpAddress` as `init` properties, so the positional record and anything that
   constructs it are unchanged. `IssuedUtc` (the last renewal) reads as "last active". Filled by
   `AuthenticationProvider.ListUserSessionsAsync`.
2. **`SessionsSection.razor`** in `Components/Shared`, beside `PasskeySection` and `PasswordSection`,
   rendered on `Profile` under the heading "Where you're signed in". A `table-cards` table with the
   `cell-*` roles: the device ("Chrome on Windows", with the app's name through
   `IOAuthClientProvider` above it for an app session: "Acme for iOS, Safari on iOS"), the IP address,
   a "This device" badge on the current session, the account, signed in, last active and expires.
3. **Revoke** on each row and **Sign out everywhere else** above the table, each through
   `ConfirmModal`, calling the existing service methods. Revoking the current session signs this
   browser out. Revoking an app's session ends it at its next renewal or API call, as today.
4. **API key sessions** never appear: `ListSessionsAsync` is the signed in user's own sessions.

### L1. Recording the device and the IP address

1. **The device is structured, not a sentence.** `SessionDevice`, a public record in
   `Corely.IAM/Security/Models`: `Browser`, `OperatingSystem` and `Type` (`SessionDeviceType`:
   `Desktop`, `Mobile`, `Tablet`, `Unknown`, in `Security/Enums`), each optional. Storing fields rather
   than "Chrome on Windows" keeps wording and language out of the data, and a field added later
   (operating system version, app version) needs no migration.
2. **Stored as JSON in a string column, typed at the mapper.** The entity holds a plain `string?`, as
   entities do; `SessionDevice.ToStoredValue()` and `SessionDevice.FromStoredValue(string?)` convert,
   the way `ResourceTypeSet` does for `ApiKeyResourceTypes`. Only a `SessionDevice` can be written,
   so nothing but its shape reaches the column. Reading ignores properties it does not know and leaves
   missing ones null, so an older build reads a newer row; unreadable JSON reads as null. No EF JSON
   column mapping: it would differ between the two providers and reach into the compiled models
   **(ours)**.
3. **Checked before it is stored.** `SessionDeviceValidator` caps each field at
   `SessionDevice.FIELD_MAX_LENGTH` (50), and `SessionDevice.STORED_MAX_LENGTH` (500) sizes the column.
   A device that fails is stored as null and logged; it never fails a sign in.
4. **Core cannot see the request**, so it asks. `IRequestOriginProvider` in
   `Corely.IAM/Security/Providers`, public, returning `RequestOrigin(SessionDevice? Device,
   string? IpAddress)`. The default, `NoRequestOriginProvider`, returns nulls and is registered with
   `TryAdd`, so a host without the Web package records nothing and breaks nothing. This is the
   `IHumanVerifier` pattern.
5. **The Web package supplies it.** `HttpRequestOriginProvider` in `Corely.IAM.Web/Security`, internal,
   reads `HttpContext.Connection.RemoteIpAddress` and the `User-Agent` header through
   `IHttpContextAccessor`, and returns nulls outside a request (a Blazor circuit after its first
   request, a background job).
6. **Never the raw header.** `UserAgent`, a record in `Corely.IAM.Web/Security`, with `Device` reading
   a `SessionDevice` from well known tokens: Edge, Chrome, Firefox, Safari, Opera; Windows, macOS, iOS,
   iPadOS, Android, ChromeOS, Linux. Anything else leaves the field null. No package: a user agent
   library is a dependency for a label that only has to be recognizable **(ours)**. Unit tested
   against a table of real headers.
7. **The words are the UI's.** `SessionDeviceExtensions.Description` in `Corely.IAM.Web/Extensions`
   turns a device into "Chrome on Windows", "Safari on iOS" or "Unknown device", since display text
   for a core model lives in the UI project.
8. **Columns on `AuthTokens`:** `Device` (`SessionDevice.STORED_MAX_LENGTH`) and `IpAddress`
   (`AuthTokenEntity.IP_ADDRESS_MAX_LENGTH`, 45, the longest IPv6 text form), both nullable, in this
   plan's migration.
9. **When they are written.** Every token, user or API key, is written by
   `SessionTokenProvider.IssueAsync`, from `AuthenticationProvider.IssueAsync` and
   `ApiKeyAuthenticationProvider`. `SessionTokenSubject` gains `Device` beside `OAuthClientId`. A new
   session takes it from the provider (or the code, L1.10); a renewal or an account switch, which keep
   the `SessionId`, take it from the row they replace. `IpAddress` is always the provider's current
   one, so the list shows where the session was last used.
10. **An app session describes the phone, not the app's HTTP library.** The user agent at
    `/oauth/token` is the app's networking stack (`okhttp`, `CFNetwork`), which identifies nothing. The
    device is read at `/oauth/authorize`, in the phone's own browser, stored on the code
    (`OAuthAuthorizationCodeEntity.Device`) and carried into the session the code creates. The IP
    address is the token request's.
11. **Behind a proxy** the remote address is the proxy's. The host turns on ASP.NET Core's forwarded
    headers middleware for its proxy, before `UseIAMWebAuthentication`; the docs say so and show it.
    IAM does not read `X-Forwarded-For` itself, since without a known proxy a caller can write it.
12. **A security setting turns the IP off.** An IP address is personal data in many jurisdictions, so
    `SecurityPolicy.RecordSessionIpAddress`, configurable from `SecurityOptions` without a platform
    account and the platform's security settings with one, on by default, placed everywhere E4 lists.
    Off, no IP is stored and the column is hidden. The device identifies no one and is always recorded.
13. **Retention** needs nothing new: the values live on the token rows, which expired cleanup, user
    deletion and account deletion already remove.

### L2. Docs

`Corely.IAM.Web/Docs/components/profile.md`, `authentication-flow.md` for the forwarded headers,
`Corely.IAM/Docs/platform.md` for the setting, and the session docs for the new fields. Its tests are in
J.

## As built

What turned out differently:

1. **The issuer is a web option.** `IAMWebOptions.OpenIdIssuer` holds it, not `IAMOptions`, because
   only the web host knows its public address. The token endpoint passes it into the redeem request.
2. **Rotating the issuer key is on `IOpenIdProviderService`**, beside `MarkIssuerKeyCompromisedAsync`,
   not on `IModificationService`. The service decorator authorizes it (Update on the platform's
   security settings), so `IssuerKeyProcessor` has a telemetry decorator and no authorization one.
3. **The first issuer key is created in its own scope**, so a request that fails afterwards cannot
   roll it back, and the processor falls back to the entity it created when a racing request wins.
4. **Codes are deleted with their account by cascade.** `OAuthAuthorizationCodes` has foreign keys to
   `Users` and `Accounts`, so no purge step was needed.
5. **A code is `id.secret`.** The row is found by id and the secret checked against a salted hash, so
   there is no unique `CodeHash` index.
6. **Discovery is our own record**, `OpenIdDiscoveryDocument`, rather than `OpenIdConnectConfiguration`,
   so the JSON carries only what IAM supports.
7. **The redeem result has no access token expiry.** `expires_in` is read from the access token itself.
8. **UserInfo returns every identity claim the user has**, whatever scope was granted. The scopes only
   shape the ID token.
9. **The IP address falls back to the replaced row** when a renewal arrives with no request origin,
   for instance from a background refresh, so a session never loses it.
10. **The sessions section asks the policy** whether IP addresses are recorded and hides the column
    when they are not.
11. **An unknown device type makes the whole device unreadable**, so a value written by a newer build reads as no device in an older one.
12. **Forwarded headers are not proved in the functional tier**, since `TestServer` sets no remote
    address. A startup filter there gives requests an address, and the unit tests cover reading it.
13. **The single use races run in the provider matrix.** SQLite serializes writers, so the integration
    tier proves the claim sequentially and SQL Server and MySQL prove it under contention.
14. **`SessionTokenProviderTests` is a new class**, since nothing tested the provider directly before.
15. **The browser test's client is served from `127.0.0.1`**, the same origin as the WebApp under test,
    so the token endpoint needed no CORS.
16. **The Profile sessions section was checked by hand** against the local WebApp on SQL Server: a
    browser session and an app session side by side, with the app named and its device under it.
17. **Proved in DocsToData on a local build**, with its `iam-schema.sql` regenerated: its web app,
    unit and integration tests pass.
18. **A code's session takes the code's id as its session id.** A request that finds the code already
    used ends every session from that code with one update by session id, so it never has to re-read
    the code, whose stale tracked copy would not show the winning session. The session is created
    before the code is claimed, and the claim records `RedeemedUtc` and `AuthTokenId` together. Of
    requests presenting one code at once, one gets tokens and the session ends anyway, as RFC 6749
    asks for a code used twice.
19. **The refresh grant is bound to its client.** It needs a registered `client_id` and refuses a refresh
    token whose session belongs to another app, or to none, before the token rotates
    (`RenewAuthTokenRequest.OAuthClientId`).

## Sources

| # | Source |
|---|---|
| S1 | RFC 6749, The OAuth 2.0 Authorization Framework: https://datatracker.ietf.org/doc/html/rfc6749 |
| S2 | The OAuth 2.1 Authorization Framework (draft): https://datatracker.ietf.org/doc/draft-ietf-oauth-v2-1/ |
| S3 | RFC 8252, OAuth 2.0 for Native Apps: https://datatracker.ietf.org/doc/html/rfc8252 |
| S4 | RFC 7636, Proof Key for Code Exchange: https://datatracker.ietf.org/doc/html/rfc7636 |
| S5 | RFC 9700, Best Current Practice for OAuth 2.0 Security: https://datatracker.ietf.org/doc/html/rfc9700 |
| S6 | OpenID Connect Core 1.0: https://openid.net/specs/openid-connect-core-1_0.html |
| S7 | OpenID Connect Discovery 1.0: https://openid.net/specs/openid-connect-discovery-1_0.html |
| S8 | RFC 8414, OAuth 2.0 Authorization Server Metadata: https://datatracker.ietf.org/doc/html/rfc8414 |
| S9 | RFC 9207, Authorization Server Issuer Identification: https://datatracker.ietf.org/doc/html/rfc9207 |
| S10 | Initiating User Registration via OpenID Connect 1.0: https://openid.net/specs/openid-connect-prompt-create-1_0.html |
| S11 | RFC 8176, Authentication Method Reference Values: https://datatracker.ietf.org/doc/html/rfc8176 |
| S12 | RFC 9068, JWT Profile for OAuth 2.0 Access Tokens: https://datatracker.ietf.org/doc/html/rfc9068 |
