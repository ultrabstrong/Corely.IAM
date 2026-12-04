# Corely.IAM

Host-agnostic, multi-tenant identity and access management for .NET applications. Drop-in authentication, authorization, RBAC, and permission management, with no external service dependencies.

> **Upgrading from 1.x?** See [MIGRATION-2.0.md](https://github.com/ultrabstrong/Corely.IAM/blob/master/MIGRATION-2.0.md). MariaDB support is removed,
> MySQL moved to Oracle's provider and its databases must be recreated, and the target framework is
> `net10.0` only. SQL Server is unaffected.

```mermaid
graph LR
    subgraph Host App
        A[IAMOptions.Create] --> B[AddIAMServices]
    end
    B --> C[IRegistrationService]
    B --> D[IAuthenticationService]
    B --> E[IRetrievalService]
    B --> F[IModificationService]
    B --> G[IMfaService]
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

## Highlights

- **Multi-tenant accounts**: users belong to multiple accounts with scoped RBAC
- **CRUDX permissions**: fine-grained Create / Read / Update / Delete / Execute per resource type
- **Token-based auth**: JWT with custom claims, no HttpContext dependency
- **System context**: headless processes (Azure Functions, background services) can call APIs without user authentication
- **Platform account**: an optional, bootstrapped account whose members' permissions apply in every account ([docs](Corely.IAM/Docs/platform.md))
- **Password recovery**: email-based recovery tokens for unauthenticated password reset
- **Multi-factor authentication**: authenticator apps (TOTP) and passkeys (WebAuthn), with recovery codes that stand in for either
- **Federated sign-in**: sign in with Google, Microsoft, GitHub, Facebook or Amazon
- **Invitation system**: token-based onboarding with expiry and revocation
- **Per-entity encryption**: account and user-scoped key pairs, stored encrypted
- **Pluggable crypto**: configure algorithms via the `IAMOptions` builder
- **Three database providers**: SQL Server, MySQL and SQLite via EF Core

## Quick Start

### 1. Create the database schema

The library never applies migrations at runtime. Create the schema with the migration tool, which
ships every provider's migrations:

```bash
dotnet tool install --global Corely.IAM.DataAccessMigrations.Cli

corely-iam-db db create -p MsSql -c "Server=(localdb)\MSSQLLocalDB;Database=CorelyIam;Trusted_Connection=True;"
```

See the [Migration CLI docs](https://github.com/ultrabstrong/Corely.IAM/blob/master/Corely.IAM.DataAccessMigrations.Cli/Docs/index.md) for deployment
scripting, environment-variable configuration, and running against MySQL or SQLite.

### 2. Register and use the services

```csharp
// Register services
var options = IAMOptions.Create(configuration, securityConfigProvider, efConfigFactory);
services.AddIAMServices(options);

// Register a user and account
var registrationService = serviceProvider.GetRequiredService<IRegistrationService>();

var userResult = await registrationService.RegisterUserAsync(
    new RegisterUserRequest("admin", "admin@example.com", "P@ssw0rd!"));

var accountResult = await registrationService.RegisterAccountAsync(
    new RegisterAccountRequest("My Organization"));
```

## Documentation

| Docs | Description |
|------|-------------|
| **[Corely.IAM](https://github.com/ultrabstrong/Corely.IAM/blob/master/Corely.IAM/Docs/index.md)** | Core library: setup, services, domains, security, architecture |
| **[Gotchas](https://github.com/ultrabstrong/Corely.IAM/blob/master/Corely.IAM/Docs/gotchas.md)** | What the library leaves to you, and what goes wrong if you miss it. Read this before storing your own rows per account |
| **[Corely.IAM.Web](https://github.com/ultrabstrong/Corely.IAM/blob/master/Corely.IAM.Web/Docs/index.md)** | Pre-built Blazor UI: auth pages, account management, RBAC visualization |
| [DevTools CLI](https://github.com/ultrabstrong/Corely.IAM/blob/master/Corely.IAM.DevTools/Docs/index.md) | Crypto operations and IAM service interaction from the command line |
| [Migration CLI](https://github.com/ultrabstrong/Corely.IAM/blob/master/Corely.IAM.DataAccessMigrations.Cli/Docs/index.md) | Database creation, migrations, and scripting |

## Solution Structure

| Project | Purpose |
|---------|---------|
| `Corely.IAM` | Core library: business logic, data access, security |
| `Corely.IAM.Web` | Blazor Server UI: pages, components, auth flow |
| `Corely.IAM.WebApp` | Host application (reference implementation) |
| `Corely.IAM.Demos.UsersOnly` | Demo app: users sign up and own their data, no accounts or roles |
| `Corely.IAM.Demos.SharedAccount` | Demo app: one team account shared by invited users, no roles to manage |
| `Corely.IAM.UnitTests` | Test suite (xUnit, Moq, AutoFixture, FluentAssertions) |
| `Corely.IAM.DevTools` | Developer CLI for crypto and IAM operations |
| `Corely.IAM.DataAccessMigrations.Cli` | Migration CLI that creates and migrates the IAM schema (published as a .NET tool) |
| `Corely.IAM.Testing` | Test only package: proves every service method of an app has a cross account attack or a reasoned exemption |
| `Corely.IAM.DataAccessMigrations.MsSql` / `.MySql` / `.Sqlite` | EF Core migrations per database provider, bundled into the CLI |
| `Corely.IAM.CompiledModel.MsSql` / `.MySql` | Optional: IAM's EF Core model built ahead of time for one provider, so an app skips building it on its first database call. Released with `Corely.IAM` at the same version |

## License

See [LICENSE](https://github.com/ultrabstrong/Corely.IAM/blob/master/LICENSE) for details.
