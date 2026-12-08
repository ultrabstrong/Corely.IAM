# Security review of the protocol implementations

**Status:** all four areas reviewed, decided and built, except P7 and P8, kept with the reasons
below. Released as Corely.IAM, both compiled models and the migration tool 8.2.0, and Corely.IAM.Web
12.2.0. F3 is unproven against Facebook itself: no app had Facebook sign in live, so the owner
released without a real sign in, and the first one shows whether Facebook accepts both requests.

| Severity | Findings |
|---|---|
| exploitable | P9 (a revoked session survives a concurrent refresh), T1 (a TOTP code works twice), T3 (unlimited second factor guesses outside sign in) |
| hardening | P1, P6, P10, P11, K1, K3, K4, K5, F1, F3, F4, T2 |
| conformance | P2, P3, P4, P5, P7, K2, F2 |
| by design | P8 |

IAM implements several well defined standards itself rather than taking a dependency for each: the
OpenID Provider, passkeys (WebAuthn), federated sign in, and TOTP. Each has been built against its
specification and tested here, but each has also been built many times elsewhere, and those other
builds have a public history of security fixes. This plan checks IAM against that collective
experience, area by area, and turns what it finds into fixes the owner chooses.

It changes no code by itself. Each area ends in a findings list in this file; the owner picks what to
build, and each area's fixes are built and released on their own.

## A. Scope

| Area | Our code | Pass |
|---|---|---|
| A1. OpenID Provider | `Corely.IAM/OAuthAuthorizationCodes`, `Corely.IAM/Security` (issuer key, ID tokens, session tokens), `Corely.IAM.Web/Pages/Authentication/Authorize.cshtml.cs`, `Corely.IAM.Web/Security/OAuth*`, `IamWebEndpointExtensions.MapIAMOpenIdEndpoints` | Full |
| A2. Passkeys | `Corely.IAM/Passkeys` (`WebAuthnProvider`, `PasskeyProcessor`), the passkey challenge entities, the profile and sign in pages that call them | Full |
| A3. Federated sign in | `Corely.IAM/Services/FederatedSignInService.cs`, `Corely.IAM/IdentityProviders`, `Corely.IAM.Web/Pages/Authentication/FederatedSignIn*`, `Corely.IAM.Web/Security/FederatedSignIn*` | Full |
| A4. TOTP | `Corely.IAM/TotpAuths` | Specification only (G) |

Order: A1, A2, A3, A4. A1 is the newest and sits in a production sign in path; A2 is the most
detailed verification code in the library; A3 relies on providers IAM does not control.

## B. Method

Every area gets the same three passes, in this order.

1. **Official test suites.** Where the standards body publishes a conformance or certification test
   tool, run it against the local WebApp and record every failure and warning. This is the most
   objective pass, so it goes first. The tool is run, never added to the solution.
2. **Fix history of mature implementations.** Pick two or three widely deployed open source
   implementations of the same standard, by adoption and age. Read their published security
   advisories, the security sections of their release notes, and the commits behind them. For each
   fix, write down the weakness in our own words and check whether IAM has it.
3. **The specification's own security guidance.** Walk the security considerations sections and the
   best current practice documents (sources below) as a checklist against our code.

Rules for the second pass:

- **Learn, never copy.** Read for the weakness, then write our fix from the specification. No code,
  structure, names or text is carried over from another implementation.
- **No product or library names anywhere:** not in this plan, code, tests, docs or commit messages.
  Another implementation is "a mature open source provider" or similar. A finding cites the
  specification clause it violates, which is the authority anyway, never another project's
  advisory.

## C. Findings

Each area adds a table under its section:

| Id | Weakness | Where in IAM | Severity | Evidence | Proposed fix | Decision |
|---|---|---|---|---|---|---|

- **Id:** area prefix and number, as `P3` for the provider, `K2` for passkeys, `F1` for federated sign
  in, `T1` for TOTP.
- **Severity:** `exploitable` (an attacker can do harm today), `hardening` (defence in depth or a
  narrow precondition), `conformance` (differs from the specification without a known attack).
- **Evidence:** a failing suite test, a reproducing test written here, or the specification clause.
- **Decision:** left empty for the owner: build, decline (with the reason), or defer.

Every `exploitable` finding gets a test that fails before its fix, at the tier the repository's test
rules choose. A finding that turns out not to apply is recorded with the reason, so the next pass does
not repeat it.

## D. A1, the OpenID Provider

**Suite.** The standards body's certification suite runs locally in containers. It needs a reachable
issuer and a registered client; the WebApp will need its issuer set to an address the suite's
container can reach (`host.docker.internal`), and a test client registered for the suite's redirect
URI. Not every test plan applies: IAM supports only public native clients with PKCE, so plans built
around client secrets, implicit or hybrid flows, or dynamic registration are recorded as not
applicable, with that reason.

**Checklist** for the other two passes, at least:

1. Redirect URI matching: exact comparison, loopback port handling, case, percent encoding, trailing
   slashes, user info and fragments, Unicode normalisation.
2. Repeated parameters in the authorize and token requests (the specification requires refusing them).
3. The authorization code: single use under concurrency, lifetime, binding to client and redirect URI,
   revocation of what a replayed code issued.
4. PKCE: method enforcement, verifier length and alphabet, refusing a downgrade to `plain`.
5. `state`, `nonce` and `iss`: echoed exactly, nonce carried into the ID token, issuer in the response
   (RFC 9207).
6. The ID token: `iss`, `sub`, `aud`, `exp`, `iat`, `auth_time`, `nonce`, `azp`, algorithm, key id,
   and what a client can be tricked into accepting.
7. Signing keys: rotation, the published key set, keys marked compromised, caching headers.
8. The refresh grant: rotation, reuse detection, client binding, lifetime limits.
9. The authorize page: CSRF on confirm, clickjacking (`frame-ancestors`), open redirects in error
   responses, `prompt` handling, a sign in forced by `login` and `max_age`.
10. The token endpoint: method and content type enforcement, cache headers, error bodies that reveal
    nothing, request size limits.
11. Discovery: every advertised value true of the server.

### A1 results

Run against the local WebApp on SQL Server with the suite's general provider plan, variant
`client_auth_type=none`, `response_type=code`, a static client. The suite sends no PKCE for a public
client except in its PKCE test, and IAM rightly refuses that, so for this run only the local WebApp
added a fixed PKCE pair to the suite's own requests before IAM saw them. That piece was never
committed. Test users signed in through the suite's scripted browser.

| Outcome | Tests |
|---|---|
| Passed | discovery, the basic flow, no nonce, claims and UI locales, login hint, `max_age=10000`, userinfo GET, unknown parameter ignored, display page and popup, valid PKCE, code reuse (immediate and after 30 seconds), missing response type, `prompt=none` signed out |
| Passed on review | the three redirect URI tests (an unregistered, path extended or query extended URI shows the error page and is never redirected to), `prompt=login` (asks the user to sign in again) |
| Failed, findings below | `max_age=1`, userinfo POST, the unsigned request object test, the refresh token test (blocked by P4) |
| Failed by design | `prompt=none` signed in and `id_token_hint`: see P8 |
| Warnings | email claims in the ID token (P7), no `name` claim and no `acr` (IAM has neither), access token in a userinfo POST body (optional) |
| Skipped | the address, phone and all scope tests: IAM does not advertise those scopes |
| Not run | key rotation, which waits for a manual rotation; IAM's own tests cover rotation |

### A1 findings

| Id | Weakness | Where in IAM | Severity | Evidence | Proposed fix | Decision |
|---|---|---|---|---|---|---|
| P1 | A parameter sent twice is treated as absent, so a repeated `state` or `nonce` is silently dropped and the flow carries on | `OAuthAuthorizeRequest.Value` | hardening | RFC 6749 §3.1: parameters must not be included more than once | Refuse a repeated parameter: on the page when it is `client_id` or `redirect_uri`, otherwise `invalid_request` to the app || Built: a repeated `client_id` or `redirect_uri` is refused on the page, any other is `invalid_request` |
| P2 | An unknown scope refuses the whole request with `invalid_scope` | `OAuthAuthorizeRequest.Failure` | conformance | OIDC Core §5.4 and RFC 6749 §3.3: scopes not understood should be ignored, and the response states what was granted | Drop unknown scopes; the token response already returns the granted `scope` || Built: unknown scopes are dropped |
| P3 | `max_age` is ignored, so an app cannot demand a recent sign in | `OAuthAuthorizeRequest`, `Authorize.cshtml.cs` | conformance | Suite `oidcc-max-age-1`; OIDC Core §3.1.2.1 | Parse `max_age`; when the session's sign in is older, treat it as `prompt=login` || Built: an older session is asked to sign in again; a value that is not a whole number is `invalid_request` |
| P4 | `prompt=consent` is refused, which blocks apps that ask for `offline_access` the way the specification describes | `OAuthAuthorizeRequest.SupportedPrompts` | conformance | Suite `oidcc-refresh-token`; OIDC Core §3.1.2.1 and §11 | Accept `consent`; it always shows the Continue page, even after a fresh sign in || Built: `consent` always shows the Continue page |
| P5 | The userinfo endpoint answers GET only | `MapIAMOpenIdEndpoints` | conformance | Suite `oidcc-userinfo-post-header`; OIDC Core §5.3.1: GET and POST must be supported | Map POST to the same handler, bearer header only || Built |
| P6 | A `request` or `request_uri` parameter is ignored, so its `state` and `nonce` are lost and the flow continues | `OAuthAuthorizeRequest.Failure` | hardening | Suite unsigned request object test: state missing, nonce mismatch; OIDC Core §6 and the `request_not_supported` error | Refuse either with `request_not_supported` / `request_uri_not_supported` || Built |
| P7 | `email` and `email_verified` go into the ID token when only the scope asked for them | `IdTokenProvider` | conformance | Suite warning; OIDC Core §5.4: scope claims come from userinfo when an access token is issued | Leave the ID token to identity (`sub` and `preferred_username`) and serve email from userinfo, or keep it and record why || Declined: kept, since a native app reads the email from the ID token without a second request, and the token goes only to the app that asked for the scope |
| P8 | `prompt=none` while signed in answers `interaction_required` instead of issuing a code | `Authorize.cshtml.cs` | none | RFC 8252 §8.6: for native apps, whose identity cannot be proven, the server should not issue codes without the user taking part; a loopback client on any port could otherwise take a code silently | Keep, by design || Declined: kept, by design |
| P9 | Renewal marks the old token used, then inserts the new one. A session revocation landing between the two revokes nothing new, and the new token is then inserted live, so a revoked session survives. Someone renewing a stolen refresh token in a loop can aim for that gap | `AuthenticationProvider.RenewUserAuthTokenAsync`, `SessionTokenProvider.ClaimRenewalAsync`, the same shape in session continuation and API key renewal | exploitable | A mature provider fixed this exact race; RFC 9700 §4.14.2 on refresh token revocation | Insert the new token first, then claim the old one; if the claim fails, revoke the new one. A revocation then always sees one of the two live. A provider matrix race test proves it || Built: renewal, session continuation and API key renewal all insert first, then claim, and revoke the new token when the claim fails |
| P10 | Our own session token validation does not name the algorithms it accepts. The keys are asymmetric, so neither an HMAC nor an unsigned token gets through, but nothing states it | `SessionTokenProvider` validation parameters | hardening | RFC 8725 §3.1 | Set `ValidAlgorithms` to the signing algorithms IAM issues || Built: the accepted algorithms are those of the keys being checked |
| P11 | The authorize page relies on the host to refuse framing. A host without `frame-ancestors` lets another site frame the Continue page and trick the click | `Authorize.cshtml.cs` | hardening | RFC 6749 §10.13, RFC 9700 §4.16 | The page sets `Content-Security-Policy: frame-ancestors 'none'` and `X-Frame-Options: DENY` itself, as it already sets `no-store` || Built: the page appends its own CSP header, so the host's policy still applies alongside it |

Checked without a finding: the return URL guard (refuses `//`, `/\` and control characters), redirect URI
comparison (exact and case sensitive, loopback only for IP literals over http, and the loopback port is the
client's own anyway), session fixation at sign in (every sign in starts a new session and token), error
pages (fixed text, nothing from the request), token endpoint method and content type, the code lifetime,
and algorithm confusion (asymmetric keys only, signatures required).

## E. A2, passkeys

**Suite.** The FIDO Alliance publishes conformance tools for relying parties. Getting access may need
an account with them; that is an unknown that the first attempt answers. If the tools are not
available, the specification pass carries this area alone and says so.

**Checklist** for the other two passes. The WebAuthn specification gives registration and
authentication verification as numbered steps; every step is compared against `WebAuthnProvider`,
and a step IAM skips is a finding unless it is recorded why it does not apply. At least:

1. Challenges: single use, expiry, bound to the ceremony and the user they were issued for.
2. Client data: type, challenge, origin, cross origin and top origin handling.
3. Authenticator data: RP ID hash, user present and user verified flags, backup flags.
4. The signature: algorithm allow list, COSE key parsing that fails closed on malformed input.
5. Signature counters: what a counter that goes backwards means and what IAM does about it.
6. Credential ownership: a credential registered to one user never signing in another, duplicate
   credential ids, the user handle.
7. Attestation: which formats are accepted, and that `none` is handled as the specification says.

### A2 results

**Suite: not run.** The FIDO Alliance's relying party conformance tools need an account with them,
which is the owner's to create, so this area rests on the other two passes. If the owner gets
access, the tools run against the local WebApp the same way the provider suite did.

**Fix history.** Mature implementations' published fixes, mapped to IAM:

- Attestation certificate chains, metadata services, certificate revocation and forged attestation
  formats: not applicable, IAM accepts `none` attestation only.
- A sign count that drops to 0 after a non zero one slipping past clone detection: not affected, IAM
  refuses it (`AdvancesSignCount`).
- CBOR decoders that allocate or evaluate untrusted input: not applicable, IAM parses no CBOR.
- Username enumeration through assertion options: not affected, options are only issued after the
  password step, to a known user.
- A passkey registered to a user named in the request rather than the signed in one: not affected,
  registration takes the user from the session.
- A challenge issued for one purpose accepted for another: not affected, challenges are bound to the
  user, the purpose and the MFA challenge.
- Origins compared by host while ignoring the port: affected, K5.

### A2 findings

| Id | Weakness | Where in IAM | Severity | Evidence | Proposed fix | Decision |
|---|---|---|---|---|---|---|
| K1 | Registration stores the public key and algorithm the browser sends beside the authenticator data, not the key inside it, and never checks they agree | `WebAuthnProvider.CheckAttestation`, `PasskeyAttestation` | hardening | WebAuthn §7.1: the credential public key is the one in the attested credential data | Read the COSE key from the attested credential data and require it to equal the submitted key, or store the COSE key itself || Built: the key is read from the authenticator data and must equal the submitted one |
| K2 | The backup eligible and backup state flags are not checked for the combination the specification refuses (state set without eligible) | `AuthenticatorData.Failure` | conformance | WebAuthn §6.1, §7.1 and §7.2 | Refuse authenticator data with backup state set and backup eligible clear || Built |
| K3 | A challenge is used up by reading it and then saving the change, so two requests with the same assertion at the same moment can both pass; the sign count update has the same race | `PasskeyProcessor.ConsumeChallengeAsync`, the sign count update | hardening | WebAuthn §13.4.3 on challenge single use; the same class as F2 | Claim the challenge with one conditional update (`UsedUtc` null), and advance the sign count with a conditional update on the stored value || Built: both are conditional updates |
| K4 | An ES256 key is accepted when it is any 256 bit curve, where ES256 means P-256 | `PasskeyAlgorithmExtensions.AcceptsKey` | hardening | RFC 9053 §2.1 and the COSE registry: ES256 is ECDSA with SHA-256 on P-256 | Require the P-256 named curve || Built |
| K5 | The origin check compares the host with the RP ID and ignores the port, so a page on another port of the same host passes | `PasskeyRelyingParty.AllowsOrigin` | hardening | A mature implementation fixed this class; WebAuthn §7.2 step on matching an expected origin | Compare the whole origin with the host's expected origins (its public origin), as the RP ID and scheme check already does in part || Built, as the owner chose: the real domain is accepted only on its scheme's default port, `localhost` on any port. IAM is configured with a domain, never a port, so this avoids a new setting; a site serving passkeys on another port would need one |

Checked without a finding: client data type and challenge, cross origin refused, the RP ID hash, the user
present flag, signature verification failing closed on malformed keys and signatures, the stored algorithm
used for verification, credential ownership (looked up by credential id and user), the user handle when
present, unique credential ids in the database, and the sign count dropping to 0.

## F. A3, federated sign in

**Suite.** There is no suite for the client side. This area is the fix history and specification
passes only.

**Checklist**, at least:

1. The correlation: `state`, `nonce` and PKCE, single use, bound to the browser that started.
2. ID token validation: signature, `alg`, `iss`, `aud`, `exp`, `nonce`, and refusing `none`.
3. Issuer validation for multi tenant providers, where the issuer varies by tenant.
4. Mix up attacks between providers, and the `iss` response parameter (RFC 9207).
5. Signing key retrieval and refresh, and what happens when a provider rotates.
6. Account linking: when an email from a provider may be trusted to link or take over an account, and
   `email_verified`.
7. Return URLs: open redirects through the start and callback endpoints.

### A3 results

**Fix history.** Mature sign in client implementations' published fixes, mapped to IAM:

- State, nonce and PKCE not bound to the provider that started the sign in: not affected, the callback
  path names the provider and must match the correlation's provider.
- The state check skipped when the callback carries no code: not affected, state is checked first.
- An ID token able to switch off its own nonce check: not affected, IAM always requires the nonce.
- Users matched by `sub` alone across providers: not affected, identities are keyed by issuer and
  subject, and Microsoft's issuer carries the tenant.
- Trusting an email a provider does not verify (the Microsoft `email` claim): not affected, Microsoft
  email counts only for personal accounts or with `xms_edov`, Google needs `email_verified`.
- Client secrets reaching logs: partly, F3.
- A callback URL built from the Host header: not affected in practice, providers accept only their
  registered redirect URIs.

### A3 findings

| Id | Weakness | Where in IAM | Severity | Evidence | Proposed fix | Decision |
|---|---|---|---|---|---|---|
| F1 | Provider ID token validation does not name the algorithms it accepts; it relies on the published keys being asymmetric | `FederationClient.ValidateIdToken` | hardening | RFC 8725 §3.1 | Set `ValidAlgorithms` to the asymmetric algorithms the providers use || Built: RS256 only, which both OpenID Connect providers use |
| F2 | A provider ID token with several audiences is accepted when ours is among them, without checking `azp` | `FederationClient.ValidateIdToken` | conformance | OIDC Core §3.1.3.7, steps 3 to 5 | When `aud` has more than one value, require `azp` to equal our client id || Built |
| F3 | Facebook's token request and token check put the app secret in the URL query string, where proxies, traces and diagnostics can record it | `FacebookProviderDefinition.TokenRequest`, `ReadIdentityAsync` | hardening | RFC 6749 §2.3.1: client credentials must not be in the request URI | Send the token request as a form POST, and the token check's app token in the `Authorization` header || Built: the token request is a form POST and `debug_token` takes the app token in the `Authorization` header. Unknown: whether Facebook accepts both, which a real sign in shows |
| F4 | The `iss` response parameter is checked only when present, even from a provider whose metadata says it always sends one | `FederatedSignInService.CompleteFederatedSignInAsync` | hardening | RFC 9207 §2.4 | Require `iss` when the provider's discovery sets `authorization_response_iss_parameter_supported` || Built: recorded in the correlation at the start of the sign in |

Checked without a finding: state checked before anything else and compared in constant time, the
correlation cookie (`__Host-`, single use, ten minutes, bound to the provider), PKCE on every OpenID
Connect provider, ID token audience, issuer per provider and tenant, signing key issuer, lifetime, nonce
and subject, the signing key refresh being limited to one retry, return URLs through the local URL guard,
and sign up refusing an unverified email or one already held by a verified user. Unknown: whether
Facebook's flow accepts PKCE now; IAM sends none to Facebook today. The first attempt to add it answers
that.

## G. A4, TOTP

TOTP is a short fixed algorithm, so it gets the specification pass only (RFC 6238 and RFC 4226): the
accepted time window, refusing a code reused within its window, constant time comparison, the secret's
length and storage, and attempt limits. A suite or fix history pass would cost more than the risk
warrants.

### A4 findings

| Id | Weakness | Where in IAM | Severity | Evidence | Proposed fix | Decision |
|---|---|---|---|---|---|---|
| T1 | A code that has already been accepted is accepted again anywhere in its window, about 90 seconds | `TotpProvider.ValidateCode`, `TotpAuthProcessor` | exploitable | RFC 6238 §5.2: the verifier must not accept the same code a second time | Store the last accepted time step per user and accept only later steps, claimed with a conditional update so two requests cannot both use it || Built |
| T2 | The code is compared with an ordinary string comparison | `TotpProvider.ValidateCode` | hardening | RFC 4226 §7.2 | Compare in constant time || Built |
| T3 | Wrong second factors outside the sign in challenge are not counted. Proving it is you (revealing a key, for one) counts only wrong passwords, so a right password with a wrong code costs nothing, and disabling TOTP takes only a code with no limit at all. Someone holding a session can keep guessing: with three valid codes in any window, about one in 333,000 per guess | `ReauthenticationProvider.VerifySecondFactorAsync`, `TotpAuthProcessor.DisableTotpAsync` and `ConfirmTotpAsync` | exploitable | RFC 4226 §7.3 on throttling; the sign in challenge already stops at five | Count failed second factors against the same lockout as failed passwords wherever a code or passkey is checked || Built, as the owner chose: a separate count of wrong authenticator codes, wherever one is checked, blocks only code entry for the lockout cooldown after the maximum attempts |

Checked without a finding: a 160 bit secret from the system's random generator, stored encrypted with the
system key, HMAC SHA-1 with dynamic truncation as RFC 4226 gives it, six digits, a 30 second step, one step
of tolerance either side, and the sign in challenge's five attempt limit.

## H. Releasing

Each area is its own piece of work: review, findings, the owner's decisions, the fixes, and a release
of the packages it touches, before the next area's fixes are built. The review of a later area may run
while an earlier area's fixes wait for decisions. When the last area ships, this plan moves to
`Plans/Completed/` with an "As built" section.

## As built

Every built finding has a test that failed before its fix, at the tier the repository's rules choose:

| Findings | Tests |
|---|---|
| P1 to P6 | `AuthorizeFlowTests`, `TokenEndpointTests` (functional), `OAuthAuthorizeRequestTests` (unit) |
| P9 | `SessionLifecycleTests` and `ApiKeyTests` (integration): a SQLite trigger revokes the session at the moment a token joins it, so the race is hit every run, not by timing |
| P10 | `SessionTokenProviderTests`: the same key re-signed as RS512 was accepted before the fix |
| P11 | `AuthorizeModelTests` (unit), since the WebApp's own headers would hide the page's |
| K1 to K4 | `WebAuthnProviderTests`, `AuthenticatorDataTests` |
| K5 | `PasskeyRelyingPartyTests` |
| K3 | `PasskeyProcessorTests`: a repository that answers with a copy read before another request used the challenge or advanced the count |
| F1 to F4 | `FederationClientTests`, `FederatedSignInServiceTests`. F1 also reproduced: an RS512 token was accepted |
| T1 to T3 | `TotpAuthProcessorTests`, `TotpProviderTests` |

**Suite rerun** after the fixes, same plan and harness:

| Test | Before | After |
|---|---|---|
| `max_age=1` | Failed | Every automatic check passed, including a later `auth_time` in the second ID token; the screenshot of the second sign in is the suite's manual review step |
| `prompt=login` | Passed on review | The same: every automatic check passed, screenshot review left |
| userinfo POST | Failed | Passed |
| Unsigned request object | Failed | Skipped by the suite, which is its result for a server that refuses request objects as unsupported |
| Refresh token | Failed (blocked by P4) | Passed |
| The three redirect URI tests | Passed on review | The same: the error page is shown and nothing is redirected |
| `prompt=none` signed in, `id_token_hint` | Failed by design | The same (P8) |

Everything else passed as before, with the same warnings (P7's email claims, no `name` or `acr`, and
the access token in a userinfo POST body). Key rotation was not run.

What differs from the proposals:

- P10 and F1 were expected to be guards only, since the keys are asymmetric. Both reproduced: the same
  RSA key under RS512 passed.
- K1 needed a reader for the COSE key in the attested credential data. It reads one map of integer
  labels to integers and byte strings, refuses anything else (duplicate labels, indefinite lengths,
  lengths past the data), and the fake authenticator in the unit tests now writes the key as a real
  one does.
- T1 and T3 add three columns to `TotpAuths` (`LastUsedTimeStep`, `FailedCodesSinceLastSuccess`,
  `LockedUtc`) in the migration `AddTotpCodeReplayAndLockout`, for all three providers, and regenerate
  both compiled models. The limit reuses `MaxLoginAttempts` and `LockoutCooldownSeconds`, so there is
  no new setting. A locked out code reads as a wrong one. Each check first reserves an attempt with
  one conditional update (under the limit and not locked), so a burst of parallel guesses that all
  read the row before the lock cannot get past it; `TotpAuthProcessorTests` proves it with a stale
  read.
- T1 adds `TimeStepOf` to the public `ITotpProvider`, a breaking change for a host with its own
  implementation; `FederatedSignInCorrelation` gains `IssuerRequired` with a default.
- Confirming TOTP now records the step of the code that confirmed it, so that code cannot also sign
  in.

## Sources

| # | Source |
|---|---|
| S1 | RFC 6749, The OAuth 2.0 Authorization Framework: https://datatracker.ietf.org/doc/html/rfc6749 |
| S2 | RFC 6819, OAuth 2.0 Threat Model and Security Considerations: https://datatracker.ietf.org/doc/html/rfc6819 |
| S3 | RFC 9700, Best Current Practice for OAuth 2.0 Security: https://datatracker.ietf.org/doc/html/rfc9700 |
| S4 | RFC 7636, Proof Key for Code Exchange: https://datatracker.ietf.org/doc/html/rfc7636 |
| S5 | RFC 8252, OAuth 2.0 for Native Apps: https://datatracker.ietf.org/doc/html/rfc8252 |
| S6 | RFC 9207, Authorization Server Issuer Identification: https://datatracker.ietf.org/doc/html/rfc9207 |
| S7 | OpenID Connect Core 1.0: https://openid.net/specs/openid-connect-core-1_0.html |
| S8 | OpenID Connect Discovery 1.0: https://openid.net/specs/openid-connect-discovery-1_0.html |
| S9 | OpenID Foundation certification and its conformance suite: https://openid.net/certification/ |
| S10 | RFC 8725, JSON Web Token Best Current Practices: https://datatracker.ietf.org/doc/html/rfc8725 |
| S11 | Web Authentication Level 3: https://www.w3.org/TR/webauthn-3/ |
| S12 | FIDO Alliance certification: https://fidoalliance.org/certification/ |
| S13 | RFC 6238, TOTP: https://datatracker.ietf.org/doc/html/rfc6238 |
| S14 | RFC 4226, HOTP: https://datatracker.ietf.org/doc/html/rfc4226 |
