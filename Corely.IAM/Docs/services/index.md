# Services

Thirteen public services form the API surface of Corely.IAM. All are registered as scoped and wrapped with audit decorators, and all but `IPlatformService` with telemetry decorators. Service-layer authorization decorators remain only on the services that still need context gating before the implementation runs.

## Service Overview

| Service | Purpose | Methods |
|---------|---------|---------|
| `IRegistrationService` | Create entities, manage relationships | 14 |
| `IDeregistrationService` | Delete entities, remove relationships | 12 |
| `IRetrievalService` | Query entities with filtering, ordering, pagination | 17 |
| `IModificationService` | Update entity properties, rotate keys | 8 |
| `IPlatformService` | Bootstrap the [platform account](../platform.md) and complete its owner's permissions | 2 |
| `IAuthenticationService` | Sign in, sign out, account switching, session management | 15 |
| `IPasswordRecoveryService` | Request recovery, validate tokens, reset passwords | 3 |
| `IEmailVerificationService` | Send, resend, check and refuse email confirmation links | 6 |
| `IMfaService` | TOTP setup, second factor status and preference, recovery codes, passkey reauthentication | 7 |
| `IFederatedSignInService` | Sign in, sign up, link and prove it is you with an identity provider | 3 |
| `IFederatedIdentityService` | List and unlink identity providers, check auth methods | 2 |
| `IOpenIdProviderService` | Issue and redeem a native app's authorization code, user info, the issuer key | 6 |
| `IInvitationService` | Create, accept, revoke, and list invitations | 4 |
| `IAuditService` | Read, export and purge [audit entries](../auditing.md), audit and platform settings, retention cleanup | 11 |

## Decorator Pattern

Services are wrapped with telemetry and audit decorators via Scrutor, and some also keep an authorization decorator:

```
TelemetryDecorator → AuditDecorator → [AuthorizationDecorator] → Service Implementation
```

- **Audit decorators** record each call through `IAuditProvider`, refusals included. See [Auditing](../auditing.md)

- **Authorization decorators** validate user/account context where a service still dereferences ambient context before handing off
- **Telemetry decorators** log method entry/exit and timing
- **`IAuthenticationService`**, `IPasswordRecoveryService`, `IRetrievalService`, `IModificationService`, and `IInvitationService` currently run without a service-layer authorization decorator because their permission/context enforcement now lives lower in the stack where the real domain work happens

Authorization decorators use `IsNonSystemUserContext()` for "self" operations (MFA, password, linked identities) that require a real user, and `HasUserContext()` / `HasAccountContext()` for targeting operations that system context can perform.

Registration order in `ServiceRegistrationExtensions.cs` determines nesting (last registered = outermost).

## Service vs Processor

| | Service | Processor |
|--|---------|-----------|
| **Visibility** | `public` | `internal` |
| **Purpose** | Orchestration, coordination | Business logic, data access |
| **Authorization** | Context validation only | CRUDX permission checks |
| **Consumers** | Host applications | Services only |

Service methods that appear "unguarded" (e.g., `RegisterUsersWithGroupAsync`) are protected at the processor level where the actual domain work happens.

## Result Pattern

All service methods return typed result objects with result codes. Business logic failures return error codes, not exceptions:

```csharp
var result = await registrationService.RegisterUserAsync(request);
if (result.ResultCode == RegisterUserResultCode.Success)
{
    var userId = result.Id;
}
```

## Topics

- [Registration](registration.md)
- [Deregistration](deregistration.md)
- [Retrieval](retrieval.md)
- [Modification](modification.md)
- [Authentication Service](authentication-service.md)
- [Password Recovery](password-recovery.md)
- [Email Verification](email-verification.md)
- [OpenID Provider](openid-provider.md)
