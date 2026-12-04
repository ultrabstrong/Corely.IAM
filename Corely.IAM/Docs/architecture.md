# Architecture

Layered architecture with decorator-based cross-cutting concerns and a typed result pattern.

## Layers

```
Services (public) → Processors (internal) → Repositories/UoW → EF Core DbContext → Database
```

- **Services**: public API surface, orchestration and coordination
- **Processors**: internal business logic, domain rules, authorization checks
- **Repositories**: data access via `IRepo<T>` and `IReadonlyRepo<T>`
- **DbContext**: `IamDbContext`, single context for all providers

## Decorator Pattern

Every service and processor is wrapped with decorators registered via Scrutor:

```
TelemetryDecorator → [AuditDecorator] → [AuthorizationDecorator] → Implementation
```

- **Audit decorators**: every service has one; it records the call through `IAuditProvider` after it runs. It sits outside authorization so refused calls are recorded. See [Auditing](auditing.md)
- **Authorization decorators**: service level decorators are only used where a context gate is still required; processor level decorators enforce CRUDX permissions
- **Telemetry decorators**: structured logging of method entry/exit

Registration order in `ServiceRegistrationExtensions.cs` matters: last registered = outermost (first to execute).

### System Context Handling

Authorization decorators distinguish between two categories of operations:

- **"Self" operations** (MFA, password, linked identities, deregister self): require a real user, blocked for system context via `IsNonSystemUserContext()`
- **"Targeting" operations** (register group, list users, etc.): system context passes through via `HasUserContext()` or `HasAccountContext()`

System context also bypasses CRUDX permission checks at the processor layer (`IsAuthorizedAsync()` returns `true`).

## Result Pattern

All operations return typed result objects with result codes. No exceptions for business logic failures:

```csharp
public record CreateUserResult(CreateUserResultCode ResultCode, string Message, Guid CreatedId);

public enum CreateUserResultCode
{
    Success,
    UserExistsError,
    ValidationError,
}
```

Common result types:
- `RetrieveSingleResult<T>`: single entity with optional effective permissions
- `RetrieveListResult<T>`: paginated list via `PagedResult<T>`
- `ModifyResult`: generic success/failure for updates

## Validation

FluentValidation is used for all input validation. Validators are auto-discovered from the assembly and injected via `IValidationProvider`.

## Database

- **Entity Framework Core** with three providers: MySQL, SQL Server, SQLite
- Entity configurations auto-discovered via reflection in `IamDbContext.OnModelCreating`
- **SQL Server constraint**: no cascade deletes on M:M relationships, so processors manually clear collections before deleting
- Migrations are in separate projects per provider
- **Case in names and emails**: SQL Server and MySQL compare text without case by default; SQLite compares it exactly. Usernames, emails (users, invitations, email verifications, federated identities), account, group, role and API key names, and permission resource types use the `NOCASE` collation on SQLite (`ComparedIgnoringCase` in their entity configurations), so `Alice` and `alice` are one user on every provider. SQLite's `NOCASE` folds only ASCII letters, so names differing only in the case of a non-ASCII letter (`Émile` and `émile`) are still two on SQLite, while SQL Server treats them as one.

## Target Framework

Corely.IAM targets `net10.0`. .NET 9 reached end of support in May 2026; .NET 10 is LTS through
November 2028.

## Time Abstraction

`TimeProvider.System` is registered as a singleton. All time-dependent code uses `TimeProvider` instead of `DateTime.UtcNow`.
