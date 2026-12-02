# OpenID Provider Service

`IOpenIdProviderService` is the core of a native app signing in through the browser. Corely.IAM.Web's
OpenID Provider endpoints call it; a host without the Web package can drive the same flow from its own
pages. See Corely.IAM.Web's [OpenID Provider](../../../Corely.IAM.Web/Docs/openid-provider.md) for the
protocol.

```csharp
var issued = await openIdProviderService.IssueOAuthAuthorizationCodeAsync(
    new IssueOAuthAuthorizationCodeRequest(clientId, redirectUri, codeChallenge, ["openid", "email"], nonce));

var redeemed = await openIdProviderService.RedeemOAuthAuthorizationCodeAsync(
    new RedeemOAuthAuthorizationCodeRequest(code, clientId, redirectUri, codeVerifier, issuer));
```

| Method | Does | Needs |
|---|---|---|
| `IssueOAuthAuthorizationCodeAsync` | A one time code for the signed in user in their current account, bound to the client, redirect URI, PKCE challenge, scopes and nonce. Lives 60 seconds; only its hash is stored | A signed in user acting for themselves. System context and API keys are refused |
| `RedeemOAuthAuthorizationCodeAsync` | Checks the code, its client, redirect URI and PKCE verifier, claims it once, and starts a new native session; with `openid`, an ID token too | Nothing: the code and verifier are the credential |
| `GetUserInfoAsync` | The caller's id, username, email and whether it is confirmed | A signed in user |
| `GetIssuerJsonWebKeySetAsync` | The issuer key's public versions | Nothing |
| `RotateIssuerKeyAsync`, `MarkIssuerKeyCompromisedAsync` | See [Key Management](../security/key-management.md#issuer-key) | System context, or Update on `platform_security_settings` in the platform account |

A redeemed code starts a session the way a sign in does, so the user must still be able to enter the
account; the code row records the session it started, and presenting the code again ends that
session. Codes are deleted with their user or account, and expired ones by
`DeleteExpiredAuthTokensAsync`.

Native sessions take `NativeSessionTtlSeconds` and `NativeSessionIdleTimeoutSeconds` instead of the
browser's lifetimes ([Platform](../platform.md#where-security-settings-come-from)). Their access token
carries a `client_id` claim. Result codes are in [Result Codes](../result-codes.md#openid-provider-result-codes).
