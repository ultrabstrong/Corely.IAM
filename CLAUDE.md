# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

Host-agnostic, multi-tenant identity and access management library for .NET applications. Provides authentication, authorization, RBAC, and permission management without external service dependencies. Targets .NET 10.0.

## Build Commands

```powershell
# Full rebuild, format, and test
.\RebuildAndTest.ps1

# Build
dotnet build Corely.IAM.slnx
```

## Testing

### Tiers

Each tier owns exactly one seam. Full reasoning, the per-item test case inventory, and the
findings from building it live in `Plans/Completed/testing-strategy.md`.

| Tier | Owns | Substrate | Project |
|------|------|-----------|---------|
| Unit | One class's logic, dependencies substituted | No database | `Corely.IAM.UnitTests`, `Corely.IAM.Web.UnitTests`, `Corely.IAM.DevTools.UnitTests`, `Corely.IAM.DataAccessMigrations.Cli.UnitTests` |
| Integration | Persistence — EF translation, schema, provider behavior | SQLite / Testcontainers | `Corely.IAM.IntegrationTests` |
| Functional | HTTP — middleware, cookies, redirects, ASP.NET pipeline | `WebApplicationFactory` in-process | `Corely.IAM.Web.FunctionalTests` |
| E2E | Browser: JS, real cookie enforcement, external redirects | Playwright, opt in | `Corely.IAM.Web.E2ETests` |

### Where does a new test go?

Walk down and stop at the **first** tier that can prove the case:

1. Provable with no database and no host? → **Unit**
2. Needs real SQL translation, real schema, or provider behavior? → **Integration**
3. Needs the HTTP pipeline — middleware, cookies, redirects, antiforgery? → **Functional**
4. Needs a real browser — JS, actual cookie enforcement, external OAuth? → **E2E**

**A case proven at tier N is never re-proven at tier N+1.** Higher tiers exercise the seam they
own, not logic that already passed below. A functional test asserting a permission calculation is
in the wrong tier — it should assert only that the pipeline surfaced the decision.

If a case seems to fit two tiers, it is usually two cases. Split it.

**`MockRepo` stays for the unit tier.** It is a hand-written re-implementation of EF semantics and
therefore can drift, but the integration tier now covers everything it cannot model — translation,
constraints, join-entity delete behavior, provider differences. Replacing it wholesale would slow
the unit suite by roughly 40x per test (measured: 1365 unit tests in ~4s against the mock; 66
integration tests in ~8s against SQLite). Put behavior that depends on the database in the
integration tier rather than trying to make the mock more faithful.

**Do not propose replacing the repository layer or `MockRepo` with the EF in-memory provider, with
raw `DbContext` injection, or with `DbSet` mocking.** All three have been evaluated against
Microsoft's own testing guidance, which recommends the repository pattern for exactly this case and
explicitly discourages the alternatives — the in-memory provider is slower than SQLite, cannot run
`ExecuteUpdateAsync` (used here for token revocation and password-recovery expiry), and is
supported only for legacy applications.

The reasoning, the sources, the honest cost, and the specific conditions that *would* justify
changing course are recorded in `Corely.DataAccess/DESIGN-RATIONALE.md`. Read it before raising the
question; if none of the listed conditions hold, the answer stands.

E2E holds only what needs a real browser: today, passkeys, which only a browser with a virtual
authenticator can prove end to end. Add to it only when the gap needs JS/Blazor, verification that a
browser *enforces* cookie attributes (rather than that the app *sets* them), or an external OAuth
redirect. Otherwise the answer is Functional.

### Running tests

The test projects run on **xunit.v3 / Microsoft.Testing.Platform**, not VSTest. `global.json` at
the repo root opts `dotnet test` into MTP mode; without it the build fails outright on .NET 10 SDK.
This changes the command line: projects and solutions are named with `--project` / `--solution`
rather than positionally, and `--filter` becomes `--filter-query` with a path expression.

```powershell
# Everything (solution-wide; this is what RebuildAndTest.ps1 runs, plus --coverage)
dotnet test --solution Corely.IAM.slnx

# Unit tier
dotnet test --project Corely.IAM.UnitTests
dotnet test --project Corely.IAM.Web.UnitTests
dotnet test --project Corely.IAM.DevTools.UnitTests
dotnet test --project Corely.IAM.DataAccessMigrations.Cli.UnitTests

# Integration tier — real EF on SQLite. No external dependencies.
dotnet test --project Corely.IAM.IntegrationTests

# Functional tier — boots the real WebApp in-process on SQLite. No external dependencies.
dotnet test --project Corely.IAM.Web.FunctionalTests

# Single test class / method. The filter is /assembly/namespace/class/method — `*` any segment.
dotnet test --project Corely.IAM.UnitTests --filter-query "/*/*/UserProcessorTests/*"
dotnet test --project Corely.IAM.UnitTests --filter-query "/*/*/UserProcessorTests/CreateUser_Fails_WhenUserExists"
```

A filter matching nothing exits **8**, not 0 — a typo'd class name looks like a clean run in the
summary but fails the exit code. Check the reported test count.

**Nothing above needs a running database, Docker, or any manual setup.** The integration and
functional tiers create their own SQLite databases, seed through the real registration service, and
drive a controllable clock — a seven-day session expiry is asserted in milliseconds, never by
sleeping.

### Provider matrix (opt-in, needs Docker)

Both shipped providers are exercised by Testcontainers. These are **skipped by default**
because spinning database containers takes minutes:

```powershell
$env:CORELY_RUN_CONTAINER_TESTS = "1"
dotnet test --project Corely.IAM.IntegrationTests --filter-query "/*/*/*ProviderMatrixTests/*"
```

If Docker is not running, start it — `Start-Process "C:\Program Files\Docker\Docker\Docker Desktop.exe"`,
then wait for `docker info` to succeed. Docker being down is never a reason to report a behavior
as unverifiable; it is a reason to start Docker.

### Browser tier (opt-in, needs Chromium)

The browser tests are **skipped by default**. They host the WebApp on Kestrel over a temporary SQLite
file and drive headless Chromium, with a virtual authenticator for passkeys:

```powershell
dotnet build Corely.IAM.Web.E2ETests
pwsh Corely.IAM.Web.E2ETests/bin/Debug/net10.0/playwright.ps1 install chromium
$env:CORELY_RUN_BROWSER_TESTS = "1"
dotnet test --project Corely.IAM.Web.E2ETests --no-build
```

CI runs them in a job of their own, installing Chromium with `--with-deps`.

**When a tier is added, its run command goes here in the same change** — a tier that exists but is
undocumented is one a future session will not find.

### Local verification capabilities

Recorded so no session claims a behavior "cannot be verified locally" without checking. All of
this is directly reachable and requires no manual setup by the user:

- **Databases** — SQLite in-memory, LocalDB, a local SQL Server instance, and any provider via
  Docker.
- **Docker** — not always running, but **startable on request**. Not a blocker.
- **The WebApp** — launchable locally (`dotnet run` in `Corely.IAM.WebApp`), with a demo dataset
  defined in `Corely.IAM.WebApp/DemoSetup/SeedWebAppDemo.ps1`.
- **Browser automation** — can drive the running app: sign in, read cookies, inspect pages.
- **Direct database access** — rows can be read and written to arrange or verify state.

Before saying something cannot be tested or verified, check it against this list.
## Code Formatting

CSharpier enforced via MSBuild integration. Files are auto-formatted on build.

**IMPORTANT for Claude Code:** After making changes, ALWAYS run `.\RebuildAndTest.ps1` to format, rebuild, and test everything before committing.

## Migrations

```powershell
# Run from repo root — all scripts target every DB provider (MySQL, SQL Server, SQLite)
.\AddMigration.ps1 "MigrationName"    # Creates migration in all providers
.\RemoveMigration.ps1                  # Removes last migration from all providers
.\ListMigrations.ps1                   # Lists migrations (no DB connection needed)
```

## Releasing

One tag releases one package: `<PackageId>-v<Version>`, where the version is exactly the
`<Version>` in that package's csproj.

```powershell
git tag Corely.IAM-v2.3.2
git push origin Corely.IAM-v2.3.2
```

- The packages are `Corely.IAM`, `Corely.IAM.Web`, `Corely.IAM.Testing` and `Corely.IAM.DataAccessMigrations.Cli`, each
  versioned independently in its own csproj. Releasing two is two tags on the same commit.
- `release.yml` fails unless the tag names one of them and its version equals the csproj's. A
  version already on nuget.org fails the push rather than being skipped.
- The migration CLI's major must equal `Corely.IAM`'s at that commit: CLI 2.x targets IAM 2.x.
- Tags are pushed only with the owner's say-so. A published version cannot be deleted.
- **Work merges and releases as it lands, one plan at a time.** The usual cycle is: pick up one plan,
  build it, merge it, bump the version, release. Plans waiting in `Plans/New/` never affect that.
- **The one exception is a file in `Plans/InProgress/`.** Before tagging, list that folder. If it is
  empty, nothing holds the release. If it has a plan, finish it or move it back to `Plans/New/` first.
  That folder check is the whole rule. Nothing else holds a release:
  - not a plan in `Plans/New/` or `Plans/Backlog/`, however related, however soon it will be picked up;
  - not `Plans/Feature-Ideas.md`;
  - not a plan being written or discussed in this session: writing a plan does not put it in progress,
    only moving its file into `Plans/InProgress/` does.

  Each plan ships on its own. Never tie two plans into one release or hold one plan's release for
  another unless the owner asks for that, and never raise either as a reason to wait.
- **A session never ends with a package left in preview.** A preview version is fine while work is in
  progress, but before the session is closed out (for instance when the owner asks whether anything is
  left), every package carrying a `-preview` version is brought to completion and released at its
  stable version. Leaving one in preview needs the owner's explicit approval, asked for by name.
- A stable package never depends on a preview one. `Corely.IAM.Web` and the migration CLI reference
  `Corely.IAM` as a project, so releasing either stable while `Corely.IAM` is in preview publishes a
  prerelease dependency; release `Corely.IAM` stable first.
- `scripts/check-package-versions.sh` runs in CI and reports any package changed since its own last
  tag without a version bump. It never fails the build.
- The old `v*` tags are history and stay.

### Proving a change in a consumer before tagging

When a change's real proof lives in a consumer (DocsToData, Corely.Billing), prove it there on a
local build before tagging, because a broken version cannot be taken back. That applies when the
change touches sessions, cookies or tokens, Blazor rendering, a migration or its generated script,
or fixes a bug a consumer found. Documentation and logic this repository's own tiers cover do not
need it.

```powershell
./scripts/Use-LocalBuild.ps1 -Package Corely.IAM.Web -Consumer C:\source\git\ultrabstrong\DocsToData
./scripts/Use-LocalBuild.ps1 -Package Corely.IAM.Web -Consumer C:\source\git\ultrabstrong\DocsToData -Revert
```

Between the two, run the consumer's affected tests, repeatedly for anything timing dependent. The
script packs `<version>-local.<timestamp>`, which never collides with the published version in
the package cache, and corrects the build's dependencies on this repository's other packages, which
packing a prerelease would otherwise give the same prerelease version. Revert before committing in
the consumer. Never pass `-p:Version` to a pack for this: it stamps the referenced assemblies too,
and the consumer fails to load them.

## Running the WebApp Locally

One command, from the repository root, in PowerShell 7:

```powershell
.\Start-LocalStack.ps1
```

It creates `Corely.IAM.WebApp/appsettings.json` for LocalDB with a fresh system key if there is none,
starts LocalDB, builds, creates or migrates the database (finding the migration history in
`__EFMigrationsHistory` on a database migrated before IAM had its own table), bootstraps the platform
account and seeds the demo users into a new database, then runs the WebApp with its startup log
visible and opens the browser. Sign in as `admin` / `Test1234`; every seeded demo user uses
`Test1234`, the platform owner `platform-owner` included. Its TOTP stays on, since a platform member
needs it to enter accounts; the script saves the secret to `DemoFeatures:PlatformOwnerTotpSecret` in
`appsettings.json`, and in Development the WebApp's code page (`_VerifyMfaAssist.cshtml`) has a
button that enters the current code. In
Development the sign-in page of the WebApp and both demo hosts has a "Demo only: quick sign in"
dropdown of the seeded users, from each host's `Pages/Authentication/_SignInAssist.cshtml`. Ctrl+C
stops it.

| Switch | Does |
|--------|------|
| `-Reset` | Drops the database first, so it is recreated and reseeded |
| `-NoSeed` | Skips the demo seed |
| `-NoRun` | Stops once the database is ready |

The seed only runs against a database the script created, because registering a user that already
exists fails. A database with data is migrated and left as it is.

The steps it automates, for doing them by hand:

### Prerequisites

1. **.NET 10.0 SDK**
2. **SQL Server** (LocalDB or full instance) — or MySQL if you change the provider

### Setup Steps

**1. Generate a system encryption key**

```powershell
cd Corely.IAM.DevTools
dotnet run -- sym-encrypt --create
# Outputs a hex key string — copy it
```

**2. Configure `Corely.IAM.WebApp/appsettings.json`**

Fill in the two required values (see `appsettings.template.json` for reference):

| Key | Value |
|-----|-------|
| `ConnectionStrings:DefaultConnection` | Your SQL Server connection string (e.g. `Server=(localdb)\MSSQLLocalDB;Database=CorelIAM;Trusted_Connection=True;`) |
| `Security:SystemKey` | The hex key from step 1 |

`Database:Provider` defaults to `"mssql"`. Change to `"mysql"` if needed.

**3. Create the database and apply migrations**

```powershell
cd Corely.IAM.DataAccessMigrations.Cli
dotnet run -- db create -p MsSql -c "your-connection-string"
```

- `db create` creates the database and applies all pending migrations
- Provider and connection string come from `--provider` / `--connection-string`, or from
  `CORELY_IAM_DB_PROVIDER` / `CORELY_IAM_DB_CONNECTION`. There is no settings file - as an
  installed tool it would live in the tool's own install directory, shared machine-wide.
- IAM records migrations in `__CorelyIamMigrationsHistory`, not the default. `--history-table`
  overrides it for databases migrated before that default existed.

**4. Run the app**

Set `Corely.IAM.WebApp` as the startup project in Visual Studio and press F5, or:

```powershell
cd Corely.IAM.WebApp
dotnet run
```

The app launches at **https://localhost:7100**.

### Optional: Seq Logging

The default config sends structured logs to [Seq](https://datalust.co/seq) at `http://localhost:5341`. If Seq isn't running, the app still works — console logging is unaffected. Remove the Seq entry from `Serilog:WriteTo` in `appsettings.json` to suppress connection warnings.

## Architecture

### Solution Structure

| Project | Purpose |
|---------|---------|
| `Corely.IAM` | Core library — business logic, data access, security (net10.0) |
| `Corely.IAM.UnitTests` | Test suite (XUnit, Moq, AutoFixture, FluentAssertions) |
| `Corely.IAM.ConsoleTest` | Console app for manual testing and demonstration |
| `Corely.IAM.DevTools` | Developer utilities for crypto operations (encryption, hashing, signing, encoding) |
| `Corely.IAM.DataAccessMigrations.Cli` | Database migration CLI, published as the `corely-iam-db` .NET tool (System.CommandLine). Its **major** version tracks `Corely.IAM`'s — CLI 2.x targets IAM 2.x — while minor and patch move independently |
| `Corely.IAM.DataAccessMigrations.MySql` | MySQL EF Core migrations |
| `Corely.IAM.DataAccessMigrations.MsSql` | SQL Server EF Core migrations |
| `Corely.IAM.DataAccessMigrations.Sqlite` | SQLite EF Core migrations, starting from the full schema at 8.1.0 |
| `Corely.IAM.Demos.UsersOnly` / `.SharedAccount` | Demo hosts for the simpler usage shapes (see `Corely.IAM/Docs/usage-shapes.md`). They use `Corely.IAM.Web`'s Razor Pages but not its Blazor assembly, and schema comes from the migration CLI. Smoke-tested in `Corely.IAM.Web.FunctionalTests/Demos`, which references them through extern aliases because every host's top-level `Program` is public |
| `Corely.IAM.Demos.Bootstrap` | Bootstrap for the demos, served as a static web asset so it is vendored once |

### Layered Architecture

```
Services (public) → Processors (internal) → Repositories/UoW → EF Core DbContext → Database
```

Processors are wrapped with **authorization + telemetry decorators** via Scrutor. Services always have audit and telemetry decorators, and only the services that still need a service-layer context gate keep authorization decorators. Service order is Telemetry, then Audit, then Authorization, then the service; `AuditDecoratorCoverageTests` fails when a service interface has no audit decorator. See `Corely.IAM/Docs/auditing.md`.
- `AuthorizationDecorator` — services validate context when needed; processors enforce permissions before calling the inner implementation
- `TelemetryDecorator` — logs operations

Registration order in `ServiceRegistrationExtensions.cs` matters: decorators are applied bottom-up (last registered = outermost).

**A cross-cutting concern is a hand-written decorator per interface, each method a thin call to a provider that holds the logic**, as `AuthorizationDecorator` calls `IAuthorizationProvider`. Do not reach for `DispatchProxy`, a source generator or any other reflection-based interception to avoid writing the per-method calls: the compiler already holds every decorator to its interface, and the provider keeps the logic in one place. A concern that seems to need interception would need it for authorization first, which is the layer that matters most and does not.

Authorization is split into two layers:
- **Service decorators** — validate context only (`HasUserContext()` / `HasAccountContext()` / `IsNonSystemUserContext()`). They do NOT check CRUDX permissions.
- **Processor decorators** — enforce specific CRUDX permission checks on resources via `AuthorizationProvider.IsAuthorizedAsync()`.

Service decorators use `IsNonSystemUserContext()` for "self" operations (MFA, password, linked identities, deregister self) that require a real user. Other operations use `HasUserContext()` / `HasAccountContext()` which allow system context to pass through.

### Domain Structure

Each domain (Accounts, Users, BasicAuths, Groups, Roles, Permissions, ApiKeys) follows a consistent folder layout:

```
Domain/
├── Entities/         # EF Core entities
├── Enums/            # Enums that are not result codes
├── Models/           # Request/response/domain models
│   └── Extensions/   # Result code conversions to the service result codes
├── Processors/       # Business logic + authorization/telemetry decorators
├── Mappers/          # Entity ↔ Model mapping
└── Validators/       # FluentValidation rules
```

### Adding a resource type

A new resource is built to the same shape as Roles, Groups and ApiKeys, end to end. Before writing a
layer, open the same file in a sibling domain and match it. A feature that seems to need its own
service, naming or layout is a question for the owner, asked before it is built, never a choice made
on the way.

| Layer | Shape |
|-------|-------|
| Type | `X.RESOURCE_TYPE` and field limits on the model, registered in `ResourceTypeRegistry` with its owner actions |
| Entity | Plain data with an `XEntityConfiguration`. Many to many through `JoinEntities.cs`, cleared before a delete |
| Mapper | `CreateXRequest.ToX()`, `X.ToEntity()`, `XEntity.ToModel()`, `XEntity.ToChildRef()`. No `new ChildRef(...)` outside a mapper |
| Validator | `XValidator` on the model, `UpdateXRequestValidator` on the update; limits read from the model |
| Processor | `CreateXAsync(CreateXRequest)`, `UpdateXAsync(UpdateXRequest)`, `DeleteXAsync(Guid id, AccountScope accountId)`, `GetXByIdAsync(Guid id, bool hydrate, AccountScope accountId)`, `ListXAsync(ListXRequest, IReadOnlySet<Guid>? authorizedResourceIds = null)`. Its requests and results are internal; a result code enum is public only when a service result carries it |
| Decorators | `XProcessorAuthorizationDecorator`: account context, CRUDX on the type and the ids, `CanGrant*` when handing something out. `XProcessorTelemetryDecorator`: `logResult: false` when the result carries a secret or token |
| Services | No service per resource. `RegisterXAsync` and `RegisterYWithXAsync` on `IRegistrationService`, `ModifyXAsync` on `IModificationService`, `DeregisterXAsync` and `DeregisterYFromXAsync` on `IDeregistrationService`, `ListXAsync` and `GetXAsync(Guid id, bool hydrate = false)` on `IRetrievalService`, each with its method in all of that service's decorators. The public `RegisterXRequest`/`RegisterXResult` and the rest live in `Corely.IAM/Models`, ids first and `AccountId` after |
| Result codes | A processor code becomes the service code through `<ProcessorCode>Extensions.To<ServiceCode>()` in the domain's `Models/Extensions` |
| Membership | On the side the existing ones use: roles on the holder (`AssignRolesToUserAsync`), members on the group (`AddUsersToGroupAsync`). Partial success reports the count and the invalid ids |
| Web | `XList` and `XDetail`, `IIamWebLinks.Xs` and `X`, a WebApp shell per component, a navigation item gated on Read, one icon used on every page that shows the type, and `Docs/components/x.md` |
| Tests | Unit: `XProcessorTests`, `XProcessorAuthorizationDecoratorTests`, `XProcessorTelemetryDecoratorTests`, mapper tests. Integration: what only EF can prove. Functional: HTTP only |

### Data Layer

- **Entity Framework Core** — primary ORM, single `IamDbContext` for all providers via `IEFConfiguration`
- Entity configurations auto-discovered via reflection in `IamDbContext.OnModelCreating`
- Three DB providers (MySQL, SQL Server, SQLite) each in separate migration projects. SQLite's history starts at 8.1.0 with one migration holding the full schema. MySQL uses
  Oracle's `MySql.EntityFrameworkCore`; MariaDB support was dropped when Pomelo stopped
  shipping (no EF 10 release, no commits since August 2025).

**SQL Server constraint**: No cascade deletes on M:M relationships. All many-to-many relationships use explicit join entities (`JoinEntities.cs`) with `DeleteBehavior.NoAction`. Processors must manually `.Include()` and `.Clear()` collections before deleting entities.

### DI Registration

- **Production**: `AddIAMServicesWithEF()` — registers EF Core repositories and UoW
- **Testing**: `AddIAMServicesWithMockDb()` — registers in-memory mock repositories

New services go in `Services/` with an interface, registered in `ServiceRegistrationExtensions.cs`. New processors go in their domain's `Processors/` folder and should follow the existing Authorization + Telemetry decorator pattern.

### Security Model

- Encryption keys stored encrypted in the database using system keys provisioned via `ISymmetricKeyStoreProvider` / `IAsymmetricKeyStoreProvider` (never in code)
- Always use `ISymmetricEncryptedValue` or `IAsymmetricEncryptedValue` — never store decrypted values as strings
- CRUDX permission model (Create, Read, Update, Delete, Execute). Every permission names exactly one resource type; there is no wildcard type. `ResourceId == Guid.Empty` covers all resources of that type
- The Owner role gets one system-defined permission per type with owner actions, declared in `RegisterResourceType(name, description, params AuthAction[] ownerActions)`; the five IAM types carry all five actions. System-defined permissions cannot be deleted or detached from the Owner role
- **Everything an account stores is deleted with the account.** A new entity or column holding an
  account id is not finished until deleting the account removes it, by cascade from the account or,
  for a row with no foreign key, in `AccountClosureProcessor.PurgeAccountDataAsync` under
  `PurgeAccountDataOnDeletion`, with a test proving it. Relying on expiry or a scheduled cleanup does
  not count. `AccountDeletionCoverageTests` fails on an entity with an account id that is neither.
- **Every processor lookup of a row by id is scoped to the account the call names.** Account owned
  entities implement `IAccountOwnedEntity`, and a by-id lookup of one is
  `scope.ByIdPredicate<TEntity>(id)`; a filter inside a larger query is
  `(scope.IsAny || e.AccountId == scope.Id)`. The scope is an `AccountScope`, required wherever a
  processor takes one. `AccountScope.Of(id)` matches that account only, and an empty or default scope
  matches nothing. `AccountScope.Any` comes only from `UserContext.CurrentAccountScope` in system
  context with no current account. Authorization matches resource ids against the caller's
  permissions, and a wildcard permission matches any id in any account, so the scoped lookup is what
  keeps the owner of one account out of another account's rows. `CrossAccountCoverageTests` attacks
  every public service method and fails when a new one has neither a case nor a reasoned exemption
- Granting is bounded: creating a permission, attaching permissions to a role, assigning roles to a user or group, and adding users to a group are refused unless the caller holds everything handed out (`IAuthorizationProvider.CanGrant*`, called from the processor authorization decorators). System context bypasses it
- Platform account: one account flagged `IsPlatformAccount`, created only by `corely-iam-db platform bootstrap`. A member's permissions there are added to their permissions in whatever account they act in (`AuthorizationProvider` loads both), and Account Read there lets them switch into any account (`IPlatformAccessProvider`). A hosted service gives its Owner role full access on every registered type at startup. See `Corely.IAM/Docs/platform.md`
- Security settings (password rules, lockout, token lifetimes, two factor) are one `SecurityPolicy`, read through `ISecurityPolicyProvider`: the platform account's saved row when it exists, `SecurityOptions` and `PasswordValidationOptions` configuration otherwise. Never read those values from `IOptions<SecurityOptions>`. Every setting has a range in constants on `SecurityPolicy`, checked by `SecurityPolicyValidator` in `AddIAMServices` (so no host can run on out of range configuration, started or not), on bootstrap and on save; a setting added to the model goes on the entity too, and `PlatformSecuritySettingsMapperTests` fails until it does
- Platform settings: one area, one page, one resource type (`platform_audit_settings` on `PlatformSettings`, `platform_security_settings` on `SecurityPolicy`), never one type per field, so a thin platform role can hold one area without the others. A host or library adds an area by appending a `PlatformSettingsPage` (title, path, icon, resource type) to `IAMWebOptions.PlatformSettingsPages` and wrapping its page in `PlatformSettingsFrame`; the menu, the `/platform-settings` redirect and the nav link show only pages whose type the user can read. IAM stores none of a host's settings
- Bot checks: `Corely.IAM.Web` knows no provider. Sign up asks an `IHumanVerifier` (a do-nothing default, registered with `TryAdd`), and the host brings the provider: its verifier, its widget in an override of the empty `Pages/Authentication/_HumanCheck.cshtml`, its CSP. Do not add a provider package, its settings or an outbound call to IAM; docs say what a verifier must check. Hosts customize IAM's Razor pages the same way through other empty partials (`_SignInAssist`, `_VerifyMfaAssist`)
- List endpoints scope their query to permitted resource ids via `IAuthorizationProvider.GetAuthorizedResourceIdsAsync` (`null` = wildcard, no clause added). The scope is folded into the predicate `ListQueryHelper` uses for both the page and the count, so paging stays correct - filtering after the query would return short pages and an inflated total. Accounts and invitations are excluded on purpose: they authorize by account membership, so their permitted ids are account ids rather than the rows being listed.
- `AuthorizationProvider` caches permissions per scope, expiring `SecurityOptions.PermissionCacheTtlSeconds` (default 30) after the load — absolute, not sliding, so an active user still refreshes. A scope-per-request host never reaches it; a long-lived scope (a Blazor Server circuit lasts the whole browser session) depends on it, since the cache is per-scope and one scope cannot invalidate another's. Hosts needing immediate invalidation inject `IAuthorizationCacheClearer` and call `ClearCache()`.
- JWT-based authentication via `AuthenticationProvider`
- Host-agnostic auth context: `IUserContextProvider` (read-only) for reading context, `IAuthenticationService` for setting context (`AuthenticateWithTokenAsync`, `AuthenticateAsSystem`) — no HttpContext dependency
- System context for headless processes: `IAuthenticationService.AuthenticateAsSystem()` creates a fully-permissioned context that bypasses permission checks but blocks "self" operations (MFA, password, linked identities). `IsNonSystemUserContext()` on `IAuthorizationProvider` gates these self operations.
- Multi-tenant user model: users exist independently of accounts (M:M relationship). There is no concept of "user A administrates user B" — account owners can register/deregister users with account entities but cannot read or modify other users directly.

## Development Patterns

### Philosophy

Favor brevity over verbosity when planning and writing code. Code that isn't written cannot break, and doesn't need to be maintained.

### Primary Constructors

Use primary constructors — all projects support C# 12+:

```csharp
// CORRECT - primary constructor
public class UserProcessor(IRepo<UserEntity> userRepo, IValidationProvider validationProvider)
{
    // ...
}

// WRONG - traditional constructor
public class UserProcessor
{
    private readonly IRepo<UserEntity> _userRepo;
    public UserProcessor(IRepo<UserEntity> userRepo) { _userRepo = userRepo; }
}

// WRONG - a field that only copies a primary constructor parameter
public class UserProcessor(IRepo<UserEntity> userRepo)
{
    private readonly IRepo<UserEntity> _userRepo = userRepo.ThrowIfNull(nameof(userRepo));
}
```

Use the parameter itself. A field is for a value derived from one (`_protector =
provider.CreateProtector(...)`), never a copy, and there is no null check on an injected dependency:
the container never passes null.

### Service Registration

New services go in `Services/` folder with interface, registered as `Scoped` in `ServiceRegistrationExtensions.cs`. Follow the existing pattern of adding Authorization and Telemetry decorators via Scrutor's `.Decorate<>()`.

### String Validation

Use `string.IsNullOrWhiteSpace()` instead of `string.IsNullOrEmpty()` for string validation:

```csharp
// CORRECT - catches null, empty, and whitespace-only strings
if (string.IsNullOrWhiteSpace(input))
    return false;

// WRONG - allows whitespace-only strings like "   "
if (string.IsNullOrEmpty(input))
    return false;
```

Only use `IsNullOrEmpty` when whitespace-only strings are intentionally valid input.

### Time Abstraction

Use `TimeProvider` instead of `DateTime.UtcNow` or `DateTimeOffset.UtcNow` for testability:

```csharp
// CORRECT - inject TimeProvider
public class MyService(TimeProvider timeProvider)
{
    public void DoWork()
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
    }
}

// WRONG - direct DateTime usage
public class MyService
{
    public void DoWork()
    {
        var utcNow = DateTime.UtcNow;
    }
}
```

`TimeProvider.System` is registered as a singleton in DI.

### Magic Strings

Use constants instead of magic strings. When a string value is used in multiple places or has semantic meaning, define it as a constant:

```csharp
// CORRECT - use defined constants
if (role.Name == Role.OWNER_ROLE_NAME) return true;

// WRONG - magic string
if (role.Name == "Owner") return true;
```

### Where constants live

**A constant lives on the type it describes.** There are no constants classes and no `Constants/`
folders.

- A limit or default of a model's field is on the model: `User.USERNAME_MAX_LENGTH`,
  `SecurityPolicy.MAX_LOGIN_ATTEMPTS_MIN`, `CreateInvitationRequest.DEFAULT_EXPIRY_SECONDS`. Entity
  configurations and validators read it from there, so a column and its validation rule cannot
  disagree.
- A well known value of a field is on the model whose field it fills: `Role.OWNER_ROLE_NAME`, the
  audit result codes on `AuditEntry`.
- A resource's type name is on the resource: `Role.RESOURCE_TYPE`, `AuditEntry.RESOURCE_TYPE`.
- An enum is never in a constants namespace; IAM's enums live in an `Enums` folder
  (`Corely.IAM.Security.Enums.AuthAction`).
- A value no public model carries goes on the entity or class that uses it:
  `MfaChallengeEntity.MAX_ATTEMPTS`, `TokenIssueContext.DEVICE_ID_CLAIM`.
- A constant is `public` only when a host has a use for it; otherwise `internal`, even on a public
  model (`SymmetricKey.KEY_MAX_LENGTH`).
- One value, one constant. Something already defined elsewhere (an email length) is read from there,
  not repeated.

### Visibility

**Public is for the API a host uses.** Services, providers (interfaces and their models), options,
the registration extensions, and the models and result code enums those take and return are public.
Processors, entities, mappers, repositories, validators and any model only a processor sees are
`internal`. A result code enum is public only when a service result carries it; one the service
converts before returning is internal. In `Corely.IAM.Web`, Razor components and page models are
public because a host renders them; service and middleware implementations are internal behind
their public interfaces.

Nothing is made public so a test or tool can reach it: add `InternalsVisibleTo` instead. A public
test method cannot take an internal enum as a parameter, so a theory types it as `Enum` and casts.

`PublicSurfaceTests` in `Corely.IAM.UnitTests` and `Corely.IAM.Web.UnitTests` enforce this. They
fail when an entity, processor, mapper, repo or validator is public, or when a public type cannot be
reached from the public API through public signatures (the roots are interfaces, options, extension
classes and, in the Web project, components and page models). Fix a failure by making the type
internal. Add it to the test's `_allowed` list only when a host needs it by name with no signature
reaching it, as with `AppRoutes`.

### Result Pattern

All operations return typed result objects with result codes. No exceptions for business logic failures:

```csharp
// Return result codes, not exceptions
return new CreateUserResult(CreateUserResultCode.UserExistsError, "Username already taken", Guid.Empty);
```

### Naming Conventions

- `Service` = public top-level coordination; `Processor` = internal business logic; `Provider` = non-domain-specific functionality; `Repo` = repository (internal)
- `Model` = domain/provider data objects; `Entity` = database data objects; `DTO` = data transfer between layers
- `_camelCase` for private fields, `PascalCase` for properties/methods, `USE_SCREAMING_SNAKE_CASE` for constants
- `Async` suffix on all async methods
- Prefix interfaces with `I`, postfix abstract classes with `Base`
- One class/enum/interface per file
- Use `using` statements (not fully qualified names); no `#region` tags; simplified collection initializers
- Use `Corely.Security` for encryption, password and token hashing, and signing with IAM's own keys. A primitive a protocol dictates, keyed with something outside IAM's key stores (TOTP's HMAC-SHA1, PKCE's SHA-256, a passkey's signature), calls `System.Security.Cryptography` directly: wrapping it would add a layer and no behavior. Domain-agnostic code goes in `Corely.Common`

### Seams for readings and conversions

**A reading or conversion of a type gets a seam of its own, not a private helper.** A conversion
between two types, or a reading of one type that anything else could want, is a contract someone
can get wrong, and as a private helper it can only be reached through the class that calls it. Give
it a home a unit test can call directly:

- **A type you own, in the same layer: a member of that type.** A record or model gets the method
  itself — `quotaContext.RemainingRatio(charged)`, `retryOptions.RetryDelay(attempt, random)`. No
  extension class for a type you can simply change.
- **A type you cannot change: an extension.** Enums, BCL types and vendor types —
  `TimeBucket.BucketStart`, `TimeSpan.AgoText`, a broker's message.
- **A type you own whose reading belongs to another layer: an extension in that layer.** Display text
  for a core model lives in the UI project; a conversion to another domain's result lives with that
  domain, so the source type never learns about it.
- **Entities stay plain data.** Their conversions go in the domain's `Mappers`.

An extension is `<Type>Extensions`, in an `Extensions` or `Mappers` folder, holding extensions of
that one type, written as a C# 14 `extension(T receiver)` block:

```csharp
internal static class TimeBucketExtensions
{
    extension(TimeBucket bucket)
    {
        public string PeriodLabel(DateTime bucketStart) => ...;
    }
}
```

Either way, name it for what comes back (`RemainingRatio`, `ToSettleQuotaResult`,
`PlaceholderConnectionString`), keep it `internal` with `InternalsVisibleTo` in the `.csproj`, and
test it directly.

**Don't**:
- leave it as a private helper on the class that happens to need it, including the instance form
  that closes over a field instead of taking a parameter;
- inline the conversion where it is used, with no seam at all;
- write an extension for a type you own and could give the member to;
- write a helper class not attached to a type — `MessageHelper`, `MappingUtils`, a grab-bag
  `Extensions.cs` or `...Messages` class holding readings of several unrelated types;
- name it for the receiver or the mechanics — `RemainingRatioOf`, `GetRatioFromContext`;
- use `this T` parameters, or make anything
  `public` purely so a test can reach it. Public is for real API only.

This covers conversions and derived readings, not every private method: a helper that only
structures the code it sits in stays where it is, and so does a private step inside an extension
class.

### Plans

Store implementation plans in `Plans/` at the repository root. When the work ships, its plan moves
to `Plans/Completed/` in the same push, with a status line saying what was released and an "As
built" section for anything that turned out differently. Never leave it for a later push.

### Rejected Ideas

[`DESIGN-DECISIONS.md`](DESIGN-DECISIONS.md) records ideas that were dropped but are easy to
remember as done - account-scoped password rules, for one. Check it before assuming such a change
exists. It is not a log of every decision: add an entry only when the user asks for one.

## UI

Every `<table>` carries `table-cards`, with its cells given the `cell-*` roles, so it reads as cards
on a phone. A table that cannot is a design question, raised before it is built.

**No GET changes state when another site started it.** The auth cookies are `SameSite=Lax` so a link from elsewhere (an email) opens signed in, and Lax is only safe while that holds. An endpoint that changes state on GET acts only when `Sec-Fetch-Site` is `same-origin` (`HttpRequest.IsSameOrigin()`) and otherwise renders a confirm button that posts with an antiforgery token, as `/signout` and `/switch-account` do. `CrossSiteRequestTests` fails when one does not. Never answer a cross site link with a page that submits itself: another site can open it.

The one exception is `/signin/callback/{provider}`, the OAuth redirection endpoint an identity provider sends the browser back to. OAuth defines it as a GET from another site and requires the client to protect it from CSRF (RFC 6749 §10.12), which it does by acting only on a response that matches the encrypted correlation cookie this browser's own `/signin/start/{provider}` set: `state` checked once, the PKCE verifier and the nonce. A request without that cookie changes nothing, and `CrossSiteRequestTests` proves it. No other endpoint takes this exception. The email confirmation link (`/confirm-email`) does not: opening it only shows "Confirm my email" and "I didn't sign up", which post.

**Corely.IAM.Web ships components, never routed Blazor pages.** The host writes a shell per page and supplies every link through `IIamWebLinks`; `HostOwnedPathsTests` fails on a `RouteAttribute` in the assembly or a page path added to `AppRoutes`, which names only the authentication endpoints. `Corely.IAM.WebApp` holds a shell for every component.

**A component's account comes from the token, never from the route.** A host puts the account in its paths and wraps the page in `AccountScope`, which switches into that account before anything renders; the component still loads everything for `UserContext.CurrentAccount`. A component that took its account from a route parameter would make a URL an authorization input.

A system defined item is marked by the SYSTEM badge under its name and GUID; user made items get no badge; there is no "Managed by" column and nothing in the Actions column.

## Documentation

`Docs/` describes **how the current version works**. Nothing else.

- **No version numbers of this library.** No "since 2.1", "fixed in 3.0.2", "1.x did X". A reader on
  an older version is served by that version's docs. Migration guides are the sole exception and
  live at the repository root, not in `Docs/`.
- **No references to `Plans/`.** Plans are working material. Never link to one from documentation and
  never cite one as the reason something is the way it is.
- **Match the house style.** Terse and code-forward: a short orienting paragraph, then examples.
  Not an essay with nested headings. Read the neighbouring files in `Docs/` before adding one.
- **No dashes as punctuation, in anything written.** No em dash, no en dash, and no hyphen standing in
  for one, in docs, plans, READMEs or comments. Use a colon, a comma, parentheses or a new sentence;
  write a range with "to". Hyphens inside words (`host-agnostic`) are fine.
- **Legacy identifiers may be named, versions may not.** "The legacy name `X` stays registered as an
  alias" is fine; "the 1.x name `X`" is not.

The full guide is [`DOCUMENTATION-STYLE.md`](DOCUMENTATION-STYLE.md) at this repository root.
