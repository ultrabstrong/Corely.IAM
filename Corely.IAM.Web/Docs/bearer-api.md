# Bearer API

A host that serves an API turns on bearer tokens and, optionally, maps IAM's token endpoints. Its own
endpoints then run with the caller's IAM context, a user's or an API key's, and IAM's services enforce
the caller's permissions. The host writes no token handling.

```csharp
builder.Services.AddIAMWeb(options => options.AcceptBearerTokens = true);

var app = builder.Build();
app.UseIAMApiResponses("/api");
app.UseIAMWebAuthentication();

app.MapIAMTokenEndpoints("/api/auth");

app.MapGroup("/api")
    .RequireAuthorization()
    .AsIAMApi()
    .MapGet("/roles", async (IUserContextProvider context, IRetrievalService retrieval) =>
        await retrieval.ListRolesAsync(new ListRolesRequest(context.GetUserContext()!.CurrentAccount!.Id)));
```

`AcceptBearerTokens` alone is enough for a host that issues tokens its own way. `MapIAMTokenEndpoints`
refuses to map without it.

An endpoint over the host's own rows still scopes them to the token's account. IAM's check does not
do that for tables it cannot see: see
[Gotchas](../../Corely.IAM/Docs/gotchas.md#permissions-do-not-keep-accounts-apart-in-your-own-tables).

## Responses

Every response under the prefix given to `UseIAMApiResponses` has one shape, success or failure:

```json
{ "resultCode": "Success", "message": null, "data": { } }
```

```json
{ "resultCode": "NotFound", "message": "Not Found", "data": null }
```

`resultCode` is what code switches on, and the HTTP status is still set. An endpoint answers with
`ApiResponse.Success(data)` or `ApiResponse.Failure(code, message)`. Whatever no endpoint wrote gets
the shape too: an empty 400, 401, 403, 404, 413 or 429, and an unhandled exception, which reports 500
and none of its detail. `HttpResponse.WriteApiFailureAsync` writes it from middleware, such as a rate
limiter's `OnRejected`. A file download is the file, and uses the shape only when it fails.

## The token endpoints

| Endpoint | Body | Returns |
|----------|------|---------|
| `POST {prefix}/apikey` | `{ "apiKey": "ciam_...", "deviceId": "billing-sync" }`, device optional | 200 with the pair in `data`, or 401 for any refusal |
| `POST {prefix}/renew` | `{ "refreshToken": "..." }` | 200 with a new pair in `data`, 409 `AlreadyRenewed` when another call of the same client renewed first, 401 when the session has ended |
| `POST {prefix}/signout` | none, with the `Authorization` header | 200, or 401 |

The pair is `{ "authToken", "refreshToken", "refreshExpiresUtc" }`. A client sends
`Authorization: Bearer <authToken>`, renews on a 401, keeps the pair the other call received on a 409,
and exchanges the key again when renewal returns 401. A spent refresh token reused after
`RefreshReuseGraceSeconds` ends the whole session.

Users do not sign in through these endpoints; their tokens come from the sign in pages. A user's
token sent as a bearer header is accepted like a key's. A native app gets a user's tokens through the
browser, from the [OpenID Provider](openid-provider.md) endpoints, and then uses `{prefix}/signout`
here like any other bearer caller.

## How a request is read

| The request has | Identity |
|-----------------|----------|
| `Authorization: Bearer` | The token's, and the cookies are ignored. An invalid token leaves the request anonymous |
| No header | The cookies', as before |

`{prefix}/signout` acts only on a bearer token, so a form on another site cannot end a cookie session
through it.

An endpoint marked `AsIAMApi()`, and any request with a bearer header, is answered 401 or 403 with a
`WWW-Authenticate: Bearer` header where a page would redirect to sign in. After an invalid token the
header reads `Bearer error="invalid_token"`.

The principal of an API key carries `ClaimTypes.NameIdentifier` and the `ApiKeyId` claim set to the
key's id, `ClaimTypes.Name` set to its name, and the account claims.

## Rate limiting

IAM ships no limits; the host sets its own with ASP.NET Core's rate limiter. Put `UseRateLimiter`
after `UseIAMWebAuthentication`, so a policy can partition by the caller the token named. A key's
principal carries its id in `ClaimTypes.NameIdentifier`, as a user's does, and a request with no token
falls back to its address, which covers the key exchange.

```csharp
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("per-caller", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? context.Connection.RemoteIpAddress?.ToString()
                ?? "anonymous",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 1, Window = TimeSpan.FromSeconds(1) }));
});

app.UseIAMWebAuthentication();
app.UseRateLimiter();

app.MapIAMTokenEndpoints().RequireRateLimiting("per-caller");
app.MapGroup("/api").RequireAuthorization().AsIAMApi().RequireRateLimiting("per-caller");
```

The built in limiters count in memory, per instance. Several instances that share one limit use a
distributed limiter, such as one backed by Redis, through the same `AddPolicy` and
`RequireRateLimiting`. A limit per tier or per key is chosen in the policy, from the claims.

## Account public keys

Opt in to serve each account's public keys as a JSON Web Key Set. Nothing is mapped unless the host
calls it, and it does not need bearer tokens turned on.

```csharp
app.MapIAMJwksEndpoints("/api/accounts").RequireRateLimiting("per-address");
```

| Route | Answers |
|-------|---------|
| `GET {prefix}/{accountId}/.well-known/jwks.json` | `200` with the raw key set as `application/jwk-set+json`, `Cache-Control: public, max-age=300` |
| The same, for an account that does not exist | `404` with an empty body, also under `UseIAMApiResponses` |

It needs no sign in and is not wrapped in `ApiResponse`, because standard clients read the raw set. The
route ends in the path those clients look for by default, so a client configured with
`{prefix}/{accountId}` as its issuer finds it. A rotated key shows within the five minute cache, so a
verifier that meets an unknown `kid` fetches again. What is listed after a rotation is in
[Key Management](../../Corely.IAM/Docs/security/key-management.md#public-keys-as-a-json-web-key-set).

It is open to anyone, so give it a rate limit. An account's existence can be learned from it by anyone
holding the id.

## Managing the account

Opt in to let a signed in caller, a person's token or an API key, manage its current account's
members and access. Nothing is mapped unless the host calls it.

```csharp
app.MapIAMAccountEndpoints("/api").RequireRateLimiting("per-caller");
```

| Routes under the prefix | Do |
|-------------------------|----|
| `/users` | List the members, remove one, give or take a role |
| `/invitations` | List, invite by email (sent by the host's `IInvitationSender` when one is registered, otherwise the token is returned once, with `delivery` saying which), revoke |
| `/groups` | List, read, create, change, delete, and add or remove members, keys and roles |
| `/roles` | List, read, create, change, delete, and add or remove permissions |
| `/permissions` | List, read, create, describe, delete |
| `/apikeys` | List, read, create (the key is returned once), rename, revoke, and give or take roles |
| `/audit` | The account's audit log, newest first, by `from`, `to`, `resourceType`, `action`, `resultCode` |

Every route works in the caller's current account and passes it to the services, which refuse an id
from another account the same way as one that does not exist. Each service checks its own permission,
so a key reaches only the types its roles hold that the platform's `ApiKeyResourceTypes` allows; a host
that wants keys to have none of this leaves those types out. Granting a role or a permission still
needs the caller to hold what it hands out. Answers use `ApiResponse`, with `403` for a refused
permission, `404` for an id not in the account, `400` for a bad body or id list and `409` for a
conflict such as a name in use. No route reads an API key's secret, the account's own keys, or a
person's password, email or two factor sign in.

## OpenAPI

The token endpoints carry names, summaries and typed results, so a host's OpenAPI document describes
them with no work. With `Microsoft.AspNetCore.OpenApi`:

```csharp
builder.Services.AddOpenApi();
app.MapOpenApi("/openapi/v1.json");
```

`Corely.IAM.WebApp` serves its document at `/openapi/v1.json`, with the bearer scheme declared and
required on every endpoint that needs authorization; see its `Api/WebAppApiExtensions.cs`.

## Outside HTTP

A host that takes tokens another way, a queue message or a gRPC call, calls
`IAuthenticationService.AuthenticateWithTokenAsync(token)` in the scope that handles it. The key
exchange is `SignInWithApiKeyAsync`. See [API keys](../../Corely.IAM/Docs/authentication.md#api-keys).
