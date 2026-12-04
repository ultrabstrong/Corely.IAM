# Corely.IAM Documentation

Host-agnostic, multi-tenant identity and access management for .NET applications. Provides authentication, authorization, RBAC, and permission management with no external service dependencies. Supports MySQL, SQL Server and SQLite.

```mermaid
graph LR
    subgraph Host App
        A[IAMOptions.Create] --> B[AddIAMServices]
    end
    B --> C[IRegistrationService]
    B --> D[IAuthenticationService]
    B --> E[IRetrievalService]
    B --> F[IDeregistrationService]
    B --> G[IModificationService]
    C & D & E & F & G --> H[Processors]
    H --> I[Repositories]
    I --> J[(Database)]

    style A fill:#4a9eff,color:#fff
    style B fill:#4a9eff,color:#fff
    style C fill:#2ecc71,color:#fff
    style D fill:#2ecc71,color:#fff
    style E fill:#2ecc71,color:#fff
    style F fill:#2ecc71,color:#fff
    style G fill:#2ecc71,color:#fff
    style H fill:#f39c12,color:#fff
    style I fill:#e74c3c,color:#fff
    style J fill:#9b59b6,color:#fff
```

- **Multi-tenant accounts**: users belong to multiple accounts with scoped RBAC
- **CRUDX permissions**: fine-grained Create/Read/Update/Delete/Execute per resource type
- **Token-based authentication**: JWT with custom claims, no HttpContext dependency
- **System context**: headless processes (Azure Functions, background services) can call APIs without user authentication
- **Password recovery**: email-based recovery tokens for unauthenticated password reset
- **Multi-factor authentication**: authenticator apps (TOTP) and passkeys (WebAuthn), with recovery codes that stand in for either
- **Federated sign-in**: sign in with Google, Microsoft, GitHub, Facebook or Amazon
- **Invitation system**: token-based onboarding with expiry and revocation
- **Platform account**: an optional, bootstrapped account whose members administer every account
- **Auditing**: every service call can be recorded, configured at the platform and per account
- **Per-entity encryption keys**: account and user-scoped key pairs, stored encrypted
- **Pluggable crypto**: configure algorithms via the `IAMOptions` builder
- **Resource type registry**: built-in + custom resource types for validation and UI

## Topics

- [Step-by-Step Setup](step-by-step-setup.md)
- [Gotchas](gotchas.md): what the library leaves to you, and what goes wrong if you miss it
- [Usage Shapes](usage-shapes.md): users only, one shared account, or full RBAC
- [IAMOptions Configuration](iam-options.md)
- [Authentication](authentication.md)
- [Authorization](authorization.md)
- [Platform Account](platform.md): administering every account from one
- [Auditing](auditing.md): who did what, configured at the platform and per account
- [Resource Types](resource-types.md)
- [Services](services/index.md)
    - [Registration](services/registration.md)
    - [Deregistration](services/deregistration.md)
    - [Retrieval](services/retrieval.md)
    - [Modification](services/modification.md)
    - [Authentication Service](services/authentication-service.md)
    - [Password Recovery](services/password-recovery.md)
- [Domains](domains/index.md)
    - [Accounts](domains/accounts.md)
    - [Users](domains/users.md)
    - [Groups](domains/groups.md)
    - [Roles](domains/roles.md)
    - [Permissions](domains/permissions.md)
    - [Basic Auths](domains/basic-auths.md)
    - [Password Recoveries](domains/password-recoveries.md)
    - [Invitations](domains/invitations.md)
    - [TOTP Auth](domains/totp-auths.md)
- [Two Factor Authentication](mfa.md)
- [Federated Sign-In](federated-sign-in.md)
    - [Google](identity-providers/google.md)
    - [Microsoft](identity-providers/microsoft.md)
    - [GitHub](identity-providers/github.md)
    - [Facebook](identity-providers/facebook.md)
    - [Amazon](identity-providers/amazon.md)
- [Security](security/index.md)
    - [Key Management](security/key-management.md)
    - [User Context](security/user-context.md)
- [Architecture](architecture.md)
- [Result Codes](result-codes.md)

### Tools

- [DevTools CLI](../../Corely.IAM.DevTools/Docs/index.md): crypto operations, IAM service interaction
- [Migration CLI](../../Corely.IAM.DataAccessMigrations.Cli/Docs/index.md): database creation, migrations, scripting

## Quick Start

```csharp
var options = IAMOptions.Create(configuration, securityConfigProvider, efConfigFactory);
services.AddIAMServices(options);

// Register a user and account
var registrationService = serviceProvider.GetRequiredService<IRegistrationService>();

var userResult = await registrationService.RegisterUserAsync(
    new RegisterUserRequest("admin", "admin@example.com", "P@ssw0rd!"));

var accountResult = await registrationService.RegisterAccountAsync(
    new RegisterAccountRequest("My Organization", userResult.CreatedUserId));
```

## Database Providers

| Provider | EF Configuration Class |
|----------|----------------------|
| SQL Server | `MsSqlEFConfiguration` |
| MySQL | `MySqlEFConfiguration` |
| SQLite | `SqliteEFConfiguration` |
