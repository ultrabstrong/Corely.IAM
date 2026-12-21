# OpenID Provider

A host's own mobile or desktop app signs a user in through the system browser: it opens the host's
sign in page, the user signs in as they do on the web (password, passkey, identity provider, two
factor), and the browser hands a one time code back to the app, which trades it for a session of its
own. This is the OAuth 2.0 authorization code flow with PKCE for native apps (RFC 8252), with OpenID
Connect ID tokens, at the standard endpoints, so a standard client library (AppAuth on iOS and
Android, `expo-auth-session`, `flutter_appauth`) configures itself from discovery.

```csharp
builder.Services.AddIAMWeb(options =>
{
    options.AcceptBearerTokens = true;
    options.OpenIdIssuer = "https://auth.example.com";
    options.OAuthNativeClients.Add(
        new OAuthNativeClient(
            "acme-ios",
            "Acme for iOS",
            ["https://app.example.com/oauth/callback", "com.example.acme:/oauth/callback"]
        )
    );
});

var app = builder.Build();
app.UseIAMWebAuthentication();
app.MapIAMOpenIdEndpoints();
```

`MapIAMOpenIdEndpoints` refuses to map without bearer tokens, without an issuer, or with a client it
cannot accept, so a mistake stops the host at startup.

## Issuer

The site's public origin, with no path, query or trailing slash: `https://auth.example.com`. Every
token and the discovery document name it, and a client checks it, so changing it signs every app out.
`http` is accepted only for a loopback address, for local development. IAM never takes the issuer
from the request's host header, which a caller controls.

## Clients

Each app is registered in code, with an id, the name users see and its exact redirect URIs. Apps are
public clients: they hold no secret and always use PKCE.

| Redirect URI | Example | Matched |
|---|---|---|
| Claimed https (universal links, app links) | `https://app.example.com/oauth/callback` | Exactly. Preferred: the operating system proves which app owns it |
| Private use scheme | `com.example.acme:/oauth/callback` | Exactly. The scheme must be a reverse domain name |
| Loopback, for desktop apps | `http://127.0.0.1/callback` | Exactly, except the port, which the app picks when it runs. `localhost` is refused |

## Endpoints

| Path | Does |
|---|---|
| `GET /oauth/authorize` | Starts a sign in. A Razor Page, so the host's layout and CSP apply |
| `POST /oauth/token` | `authorization_code` and `refresh_token` grants, form encoded |
| `GET` or `POST /oauth/userinfo` | The signed in user's identity, for a bearer token in the `Authorization` header |
| `GET /oauth/jwks` | The public keys ID tokens are signed with |
| `GET /.well-known/openid-configuration` | Discovery |

The token endpoint answers in OAuth's own JSON, `{ "error": "invalid_grant", "error_description": "..." }`,
never `ApiResponse`, so keep `/oauth` outside the prefix given to `UseIAMApiResponses`. Every token
response carries `Cache-Control: no-store`.

## The flow

1. The app opens `/oauth/authorize` with `response_type=code`, its `client_id` and `redirect_uri`, a
   `state`, a PKCE `code_challenge` with `code_challenge_method=S256`, the `scope`
   (`openid profile email offline_access`, any of them; others are ignored) and an optional `nonce`.
2. An unknown client or a redirect URI it did not register is refused on the page and never redirected
   to, and so is a repeated `client_id` or `redirect_uri`. Anything else wrong goes back to the app
   with `error` and the `state`: any other repeated parameter is `invalid_request`, and a `request` or
   `request_uri` parameter is `request_not_supported` or `request_uri_not_supported`.
3. The request is sealed in the `__Host-oauth_authorize` cookie for ten minutes, and a signed out user
   goes through the ordinary sign in pages and comes back. Nothing on those pages changes.
4. A browser that was already signed in is asked "Continue to {app} as {user}?", with "Switch account"
   and "Not you?". A user who signed in during this request is not asked again.
5. The code goes back through a page, not a redirect: "Returning you to {app}" navigates by script,
   with a link for a browser without one. A host CSP of `form-action 'self'` would otherwise block the
   last hop to a private use scheme. The redirect carries `code`, `state` and `iss`.
6. The app posts the code, its `redirect_uri`, `client_id` and the PKCE `code_verifier` to
   `/oauth/token` within 60 seconds, with an optional `device_id` (see [Sessions](#sessions)). A
   code works once; presenting it again ends the session it started.
7. The answer is `access_token`, `token_type`, `expires_in`, `refresh_token`, `id_token` (with
   `openid`) and `scope`. The access token is an IAM session token: send it as
   `Authorization: Bearer` to the host's API, renew it with the `refresh_token` grant, and end it with
   `POST {prefix}/signout` from [`MapIAMTokenEndpoints`](bearer-api.md).
8. The `refresh_token` grant takes the app's `client_id` too, and refuses a refresh token issued to
   any other app, or to a browser, with `invalid_grant` before anything is renewed.

`prompt` takes `login` (sign in again first), `consent` (always ask "Continue to {app}?", even right
after signing in), `select_account`, `create` (open sign up) and `none` (answer `login_required`,
`account_selection_required` or `interaction_required` without showing anything). `max_age` asks a
browser whose session signed in longer ago than that many seconds to sign in again.

The authorize page refuses to be framed (`frame-ancestors 'none'` and `X-Frame-Options: DENY`) on
its own, whatever the host's CSP says.

## Sessions

The code starts a new session with its own device id, so the app lists and is revoked apart from the
browser it came through: users see it in "Where you're signed in" on their profile. App sessions last
the native session lifetime and idle timeout, 90 and 30 days by default, rather than the browser's;
see [Platform](../../Corely.IAM/Docs/platform.md#where-security-settings-come-from).

Without a `device_id` every code starts a session of its own, so an app that signs in again, or is
reinstalled, leaves its earlier sessions listed until they expire. An app that sends one keeps one
session per phone: the new session ends any earlier unrevoked session of the same user, app and
`device_id`, in any account, refresh tokens included, and leaves other apps and other users alone.
The ending is audited as `RevokeReplacedDeviceSessions`, an Update on the user (see
[Auditing](../../Corely.IAM/Docs/auditing.md)). Refreshing keeps the device id.

```http
POST /oauth/token
Content-Type: application/x-www-form-urlencoded

grant_type=authorization_code&code=...&redirect_uri=...&client_id=app&code_verifier=...&device_id=7f3c9a1e-5b2d-4c8e-9a61-2f0d4b7e8c15
```

`device_id` is 1 to 128 characters from `A` to `Z`, `a` to `z`, `0` to `9`, `-`, `.`, `_` and `~`;
anything else is `invalid_request`, and an empty value counts as omitted. Generate it once per
install (a random UUID kept in the app's secure storage) and send it with every code. The session
stores it as `oauth:{client_id}:{device_id}`, so it never matches another app's device id or a
browser's device cookie.

The session describes the phone, not the app: the device is read in the phone's browser at
`/oauth/authorize`, since the token request comes from the app's HTTP library.

Signing out in the app ends only the app's session. An app that wants no browser session at all opens
sign in in an ephemeral browser session (`prefersEphemeralWebBrowserSession` on iOS).

## ID tokens

`iss`, `sub` (the user's id), `aud` (the client id), `exp`, `iat`, `auth_time` (when the browser
session signed in), `nonce` when sent, `preferred_username` with `profile`, and `email` and
`email_verified` with `email`. ID tokens carry no account: the account belongs to the session. They
are signed RS256 with an IAM wide issuer key; see
[Key Management](../../Corely.IAM/Docs/security/key-management.md#issuer-key).

## The app's half

The app opens the authorization URL in the system browser, never an embedded web view, receives the
redirect, checks `state`, and redeems the code. AppAuth does all of it from the issuer alone:

```swift
OIDAuthorizationService.discoverConfiguration(forIssuer: URL(string: "https://auth.example.com")!) { configuration, _ in
    let request = OIDAuthorizationRequest(
        configuration: configuration!,
        clientId: "acme-ios",
        scopes: ["openid", "profile", "email"],
        redirectURL: URL(string: "com.example.acme:/oauth/callback")!,
        responseType: OIDResponseTypeCode,
        additionalParameters: nil)
}
```

Keep the tokens in the Keychain or the Android Keystore.

## Rate limiting

Give the endpoints a limit with ASP.NET Core's rate limiter, as for the other endpoints; the access
token's `client_id` claim lets a policy partition by app.
