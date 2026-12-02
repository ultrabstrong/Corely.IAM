# Third party apps

**Status:** backburner. Designed so it fits the first party OpenID Provider, not planned for building.
Moves to `Plans/New/` only if a host needs outside apps to reach its API. Before it moves, it gets the
first party plan's section I treatment (every file, table, model and decorator named against the code
as it stands then), which is not done here because that plan's build creates most of what this one
would point at.

`Plans/Completed/openid-provider.md` lets a host's own apps sign users in through the browser. This plan is
the rest of the same provider: apps built by someone else, which a user lets act for them. It adds to
those endpoints and changes none of them.

Two levels, in the order they would be built:

1. **Delegated API access.** An outside app asks for "read your documents", the user agrees, and the
   app gets a token that can do only that, in that user's account. This is the part a host is likely
   to want.
2. **"Sign in with {host}".** An outside app asks only for who the user is (`openid profile email`).
   It falls out of level 1 for free (a client whose scopes are identity only), so it is not a separate
   build. Nobody is expected to use it on its own.

Citations `[S#]` refer to the sources in `Plans/Completed/openid-provider.md`, plus those [below](#sources).

## A. What the first party plan already provides

Its section H lists these as built for this plan; its section I says where each lives.

1. `/oauth/authorize`, `/oauth/token`, `/oauth/userinfo`, `/oauth/jwks`, discovery, the issuer signing
   key (`IssuerAsymmetricKeys`) and ID tokens, all on `IOpenIdProviderService`.
2. A client lookup (`IOAuthClientProvider`) whose only source is the host's code registrations. This
   plan adds a stored source behind it.
3. `AuthTokens.OAuthClientId` on every session row and a `client_id` claim in every access token, so a
   session knows which app holds it.
4. The confirm page in the authorize flow, which is where consent goes.
5. Rejecting any scope it does not know with `invalid_scope`, so adding scopes changes no client that
   works today.
6. "Where you're signed in" on the profile (its section L): every session with its app, device and IP
   address, and revoke. A third party app's sessions show there with no change.
7. Native session lifetimes (its section E), which apply to every session with an `OAuthClientId`.

## B. Clients as data

1. **`OAuthClientEntity`**: `Id`, `ClientId` (public, random), `AccountId` (the owner), name,
   description, logo URL, homepage, privacy and terms links, redirect URIs, the scopes it may ask for,
   whether it is confidential, `IsSuspended`, created and modified times.
2. **Owned by an account, used by any account** **(ours, recommended; question F1)**. A developer
   registers an app in their own account, as with GitHub OAuth apps. Users of any account can
   authorize it, and its token acts in the account the user chose, never the owner's. The owner
   account manages only the app's description and secrets. Deleting the owner account deletes the app,
   its secrets and every grant to it in every account, which is the account deletion rule applied to a
   row other accounts point at.
3. **A resource type, `oauth_clients`**, with owner actions, in `ResourceTypeRegistry`. Built as
   CLAUDE.md's "Adding a resource type" says: processor, decorators, `RegisterOAuthClientAsync` on
   `IRegistrationService` and the rest, `OAuthClientList` and `OAuthClientDetail` components.
4. **Confidential clients** get secrets the way API keys do: two slots, only a SHA-256 hash stored,
   shown once, rotated one slot at a time, sent as `client_secret_basic` or `client_secret_post`
   [S1 §2.3.1]. `private_key_jwt` [S13] later if anyone asks. A confidential client still uses PKCE
   [S2 §4.1.1].
5. **Public third party clients** (another company's mobile app) are allowed, with PKCE and no secret.
   Their consent is asked every time when the redirect is a private use scheme, since any app can claim
   one [S3 §8.6]; with a claimed https redirect a remembered grant is enough.
6. **Redirect URIs** follow the first party rules (`OAuthNativeClient.Accepts`), plus: a confidential
   client's must be https.
7. **One lookup for both kinds.** `IOAuthClientProvider` answers from `IAMWebOptions.OAuthNativeClients`
   first and the stored clients second; a stored client cannot take a client id a registration uses.
8. **The platform can suspend any app.** Platform Update on `oauth_clients` sets `IsSuspended`, which
   refuses new authorizations and ends its sessions in every account.

## C. Scopes

1. **The host defines its scopes in code** (fixed, a registration), because a scope names part of the
   host's API:
   ```csharp
   options.AddScope("documents.read", "Read your documents", (Document.RESOURCE_TYPE, AuthAction.Read));
   ```
   Each scope is a set of resource types and actions. IAM's own types can be scoped the same way.
2. **A platform setting caps them**, as `ApiKeyResourceTypes` caps keys: `DelegatedResourceTypes`,
   configurable from appsettings without a platform account and from the platform settings with one,
   empty by default. A scope whose types are not all allowed is not offered.
3. **OpenID scopes** (`openid`, `profile`, `email`) carry no permissions. `offline_access` [S6 §11]
   asks for a refresh token; without it the app gets only an access token.
4. **The token's permissions are the intersection** of what the user holds in that account and what
   the granted scopes name, per resource type and action. `AuthorizationProvider` already narrows a
   key's permissions by `ApiKeyResourceTypes` after loading them; a delegated session narrows the
   user's the same way, by type and by each CRUDX flag. An app can therefore never exceed the user,
   and losing a role takes effect within the permission cache's TTL, as it does for the user.
5. **Grant bounds hold without new code.** Granting checks that the caller holds what it hands out,
   and the caller's holdings are the narrowed set.

## D. Consent

1. **The confirm page becomes the consent page** for third party clients: the app's name, logo, owner,
   links, and one line per scope, with the account it will act in and an account picker for a user in
   several. "Allow" posts with antiforgery; "Deny" redirects back with `access_denied` [S1 §4.1.2.1].
2. **Unverified apps say so.** An app the platform has not marked verified shows a warning on the
   consent page **(ours)**. Marking verified is Platform Update on `oauth_clients`.
3. **`OAuthGrantEntity`**: `UserId`, `AccountId`, `OAuthClientId`, the granted scopes, created and last used
   times. A later request for no more than was granted skips the page (except B5); one for more shows
   only what is new. `prompt=consent` always shows it.
4. **Revoking.** The profile gets "Connected apps" beside "Where you're signed in": each grant, its
   account, its scopes and when it was last used, with Revoke, which deletes the grant and ends its
   sessions. The two differ on purpose: revoking a session leaves the grant, so the app can ask again
   without the consent page; revoking the grant ends every session and the next request asks again.
   An account owner sees the grants in their account and can revoke any of them, with Read and Delete
   on a new `oauth_grants` type.
5. **Account policy** (question F2): an account may refuse third party apps entirely, or allow only a
   list, as an account setting.

## E. Sessions and tokens

1. **`UserContext` gains the client** when the session belongs to one. `IsNonSystemUserContext()` is
   false for a third party session, so it cannot change a password, two factor, linked identities,
   reveal a key, delete the user or create a grant. First party sessions are unaffected.
2. **Revocation endpoint** [S14]: `POST /oauth/revoke` for an access or refresh token, authenticated as the
   client when confidential. AppAuth calls it on sign out.
3. **Audit** records the client: `AuditEntryEntity` gains `ActorOAuthClientId`, so the account's log reads
   "alice via Acme Sync". The audit cohort is unchanged.
4. **Rate limits** stay the host's. The `client_id` claim lets a policy partition by app.
5. **Lifetimes and devices.** A third party session takes the native lifetimes, being an
   `OAuthClientId` session. A public client's session records the device read at `/oauth/authorize`, as
   a first party one does. A confidential client holds its tokens on its own server, so the browser the
   user consented in says nothing about where the session lives: its session stores no device, and the
   list shows the app's name and the IP address its server renews from **(ours)**.
6. **Separate resource servers.** A host whose API runs in another process today validates IAM tokens
   by calling IAM in process. An outside resource server would need token introspection [S15] or
   tokens it can verify alone [S12]. Not designed here; added only if a host splits its API out.

## E2. Hardening, for first and third party apps alike

Deferred from `Plans/Completed/openid-provider.md` (its decision F6). Each stands alone.

1. **End session endpoint** (OpenID Connect RP Initiated Logout 1.0 [S16]): signing out in an app also
   ends the browser session, for shared devices. A GET from another app, so it shows a confirm page
   under CLAUDE.md's cross site GET rule, which the spec allows. `post_logout_redirect_uri` is
   registered per client and matched exactly.
2. **DPoP** [S17]: the app holds a key in the device's secure hardware and proves it on every request,
   so a stolen refresh or access token is useless alone. Needs a proof check on every API request and a
   replay cache shared across instances. Opt in per client.

## F. Open questions for the owner

1. **Who registers apps:** any account, for use by any account (recommended, B2); only the platform,
   as a curated list; or each account, for its own users only?
2. **Account policy:** may an account refuse or allow list third party apps (D5), and is the default
   open or closed?
3. **Verification:** is the unverified warning (D2) enough, or must the platform approve an app before
   any user outside its owner account can authorize it?

## G. Tests

1. **Unit.** Scope to permission intersection per CRUDX flag, the `DelegatedResourceTypes` cap,
   consent skip and step up rules, the public client always ask rule, client secret checks, suspension,
   the self operation refusals, and the decorators of the new types.
2. **Integration.** Client, secret and grant rows on both providers; deleting the owner account removes
   grants in other accounts; deleting a user or an account removes their grants.
3. **Functional.** The consent page and its posts, `access_denied`, client authentication at `/oauth/token`,
   `/oauth/revoke`, and `CrossAccountCoverageTests` cases: a grant in account A never yields a token that
   reads account B, and the owner account of an app reads nothing of the accounts that use it.
4. **Browser.** A confidential client through consent, and a revoke that ends its session.

## Sources

In addition to S1 to S12 in `Plans/Completed/openid-provider.md`:

| # | Source |
|---|---|
| S13 | RFC 7523, JWT Profile for OAuth 2.0 Client Authentication: https://datatracker.ietf.org/doc/html/rfc7523 |
| S14 | RFC 7009, OAuth 2.0 Token Revocation: https://datatracker.ietf.org/doc/html/rfc7009 |
| S15 | RFC 7662, OAuth 2.0 Token Introspection: https://datatracker.ietf.org/doc/html/rfc7662 |
| S16 | OpenID Connect RP Initiated Logout 1.0: https://openid.net/specs/openid-connect-rpinitiated-1_0.html |
| S17 | RFC 9449, OAuth 2.0 Demonstrating Proof of Possession (DPoP): https://datatracker.ietf.org/doc/html/rfc9449 |
