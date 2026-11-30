# IAuthenticationService

Manages sign-in, sign-out, account switching, and user session management. See [Authentication](../authentication.md) for the full flow and token details.

## Methods

| Method | Parameters | Returns |
|--------|-----------|---------|
| `SignInAsync` | `SignInRequest` | `SignInResult` |
| `SwitchAccountAsync` | `SwitchAccountRequest` | `SignInResult` |
| `ListSessionsAsync` | *(none)* | `RetrieveListResult<UserSession>` |
| `RevokeSessionAsync` | `RevokeSessionRequest` | `ModifyResult` |
| `RevokeOtherSessionsAsync` | *(none)* | `ModifyResult` |
| `SignOutAsync` | `SignOutRequest` | `bool` |
| `SignOutAllAsync` | *(none)* | `void` |
| `StartPasskeyMfaAsync` | `StartPasskeyMfaRequest` | `StartPasskeyVerificationResult` |
| `VerifyMfaAsync` | `VerifyMfaRequest` | `SignInResult` |
| `RenewAuthTokenAsync` | `RenewAuthTokenRequest` | `RenewAuthTokenResult` |
| `DeleteExpiredAuthTokensAsync` | *(none)* | `DeleteExpiredAuthTokensResult` |

## Usage

### Sign In

```csharp
var result = await authenticationService.SignInAsync(
    new SignInRequest("jdoe", "P@ssw0rd!", deviceId));

if (result.ResultCode == SignInResultCode.Success)
{
    var token = result.AuthToken;
    var tokenId = result.AuthTokenId;
    var refreshToken = result.RefreshToken;
}
```

### Renew

```csharp
var renewed = await authenticationService.RenewAuthTokenAsync(
    new RenewAuthTokenRequest(refreshToken));
```

Returns a new access token and a new refresh token, and spends the old refresh token. A spent one
presented again returns `RefreshTokenReusedError` and ends the session, or
`RefreshTokenAlreadyRotatedError` within the reuse grace. See
[Authentication](../authentication.md#renewal).

### Switch Account

```csharp
var result = await authenticationService.SwitchAccountAsync(
    new SwitchAccountRequest(targetAccountId));
```

Issues a new token scoped to the target account. Revokes the previous token.

### Sign Out

```csharp
// Single session
var success = await authenticationService.SignOutAsync(
    new SignOutRequest(tokenId.ToString()));

// All sessions
await authenticationService.SignOutAllAsync();
```

### Session Management

```csharp
var sessions = await authenticationService.ListSessionsAsync();

var revokeResult = await authenticationService.RevokeSessionAsync(
    new RevokeSessionRequest(sessionId));

var revokeOthersResult = await authenticationService.RevokeOtherSessionsAsync();
```

`ListSessionsAsync()` returns active tracked sessions for the current user. `RevokeSessionAsync()` revokes a selected active session by tracked token ID. `RevokeOtherSessionsAsync()` revokes all other active sessions while preserving the current one.

### Sign In with an Identity Provider

Signing in with Google, Microsoft, GitHub, Facebook or Amazon is on `IFederatedSignInService`. See
[Federated Sign-In](../federated-sign-in.md).

### Verify MFA

Complete a two-phase sign-in when TOTP is enabled:

```csharp
var result = await authenticationService.VerifyMfaAsync(
    new VerifyMfaRequest(challengeToken, totpCode));
```

Accepts either a 6-digit TOTP code or a recovery code in `XXXX-XXXX` format. See [MFA](../mfa.md) for full flow.

## Result Codes

| Code | Meaning |
|------|---------|
| `Success` | Authentication succeeded |
| `UserNotFoundError` | Username not found |
| `InvalidPasswordError` | Password incorrect |
| `AccountLockedError` | Too many failed attempts |
| `AccountNotFoundError` | Target account not found (switch) |
| `AuthorizationError` | Not authorized |
| `MfaRequiredChallenge` | The user has a second factor; challenge issued, with `SecondFactors` |
| `InvalidMfaCodeError` | TOTP or recovery code invalid |
| `MfaChallengeExpiredError` | Challenge expired or already used |
| `TwoFactorRequiredError` | Platform member without TOTP entering the platform account or an account they do not belong to |

## Authorization

- `SignInAsync` does not require prior authentication
- `SwitchAccountAsync` requires user context
- `RenewAuthTokenAsync` needs only the refresh token
- `ListSessionsAsync`, `RevokeSessionAsync`, `RevokeOtherSessionsAsync`, `SignOutAsync`, and `SignOutAllAsync` require a non-system user context
- `DeleteExpiredAuthTokensAsync` requires system context

## Notes

- `SignInAsync` does not require prior authentication. It is the entry point
- Only the telemetry decorator is applied (no authorization decorator) since sign-in must work without existing context
- Login failure counting and lockout are handled at the processor level
