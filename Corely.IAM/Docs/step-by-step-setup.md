# Step-by-Step Setup

Integrate Corely.IAM into a host application in 8 steps.

## 1) Install Packages

```bash
dotnet add package Corely.IAM
```

The Corely.IAM package includes `Corely.DataAccess` and `Corely.Security` as transitive dependencies.

## 2) Create a Security Configuration Provider

Implement `ISecurityConfigurationProvider` to supply the system encryption key. This key encrypts all stored key material in the database.

```csharp
public class SecurityConfigurationProvider(IConfiguration configuration)
    : ISecurityConfigurationProvider
{
    public ISymmetricKeyStoreProvider GetSystemSymmetricKey()
    {
        var key = configuration["Security:SystemKey"]
            ?? throw new InvalidOperationException("System key not configured");
        return new InMemorySymmetricKeyStoreProvider(key);
    }
}
```

Generate a key with the [DevTools CLI](../../Corely.IAM.DevTools/Docs/index.md):

```bash
cd Corely.IAM.DevTools
dotnet run -- sym-encrypt --create
```

Note: Store the system key securely (environment variable, key vault, etc.). Never commit it to source control.

## 3) Choose a Database Provider

Create an `IEFConfiguration` factory for your database. See the [Corely.DataAccess configuration docs](https://github.com/ultrabstrong/Corely/tree/master/Corely.DataAccess/Docs) for details.

```csharp
Func<IServiceProvider, IEFConfiguration> efConfig = sp =>
    new MsSqlEFConfiguration(connectionString, sp.GetRequiredService<ILoggerFactory>());
```

| Provider | Configuration Class | Connection String Example |
|----------|-------------------|--------------------------|
| SQL Server | `MsSqlEFConfiguration` | `Server=(localdb)\MSSQLLocalDB;Database=CorelIAM;Trusted_Connection=True;` |
| MySQL | `MySqlEFConfiguration` | `Server=localhost;Database=CorelIAM;Uid=root;Pwd=password;` |
| SQLite | `SqliteEFConfiguration` | `Data Source=corely-iam.db` |

The factory serves IAM's DbContext only. If the host has DbContexts of its own that take an
`IEFConfiguration`, register one for them. IAM does not.

## 4) Configure IAMOptions

```csharp
var options = IAMOptions.Create(builder.Configuration, securityConfigProvider, efConfig);
```

Optionally register custom resource types or override crypto algorithms:

```csharp
var options = IAMOptions.Create(builder.Configuration, securityConfigProvider, efConfig)
    .RegisterResourceType("invoice", "Customer invoices", AuthAction.Read, AuthAction.Update)
    .RegisterResourceType("report", "Financial reports")
    .UseSymmetricEncryption(SymmetricEncryptionConstants.AES_CODE);
```

The actions after a type's description are what an account owner gets on it. A type registered with
none gives the owner no access to it.

See [IAMOptions Configuration](iam-options.md) for all options.

## 5) Register Services

```csharp
builder.Services.AddIAMServices(options);
```

This single call registers all IAM services, processors, repositories, validators, security providers, and the resource type registry.

## 6) Apply Migrations

Use the [Migration CLI](../../Corely.IAM.DataAccessMigrations.Cli/Docs/index.md) to create the database and apply migrations:

```bash
dotnet tool install --global Corely.IAM.DataAccessMigrations.Cli
corely-iam-db db create -p MsSql -c "your-connection-string"
```

The provider and connection string can also come from `CORELY_IAM_DB_PROVIDER` and
`CORELY_IAM_DB_CONNECTION`. There is no settings file.

## 7) Set User Context

After authenticating a user (e.g., validating a JWT or cookie), set the user context so IAM services can enforce authorization:

```csharp
var authService = serviceProvider.GetRequiredService<IAuthenticationService>();
var result = await authService.AuthenticateWithTokenAsync(token);
```

If using `Corely.IAM.Web`, the `AuthenticationTokenMiddleware` handles this automatically.

## 8) Use Services

Resolve any of the five services from DI and start managing identities:

```csharp
var registration = serviceProvider.GetRequiredService<IRegistrationService>();
var authentication = serviceProvider.GetRequiredService<IAuthenticationService>();
var retrieval = serviceProvider.GetRequiredService<IRetrievalService>();
var modification = serviceProvider.GetRequiredService<IModificationService>();
var deregistration = serviceProvider.GetRequiredService<IDeregistrationService>();
```

Register a user, sign in, and create an account:

```csharp
var userResult = await registration.RegisterUserAsync(
    new RegisterUserRequest("jdoe", "jdoe@example.com", "P@ssw0rd!"));

var signIn = await authentication.SignInAsync(
    new SignInRequest("jdoe", "P@ssw0rd!", "device-1"));

var accountResult = await registration.RegisterAccountAsync(
    new RegisterAccountRequest("Acme Corp"));
```

When your app stores its own rows per account, scope every lookup to
`UserContext.CurrentAccount.Id`. A permission check alone does not keep accounts apart in your tables:
see [Gotchas](gotchas.md#permissions-do-not-keep-accounts-apart-in-your-own-tables).

## 9) (Optional) Configure Identity Providers

To let users sign in with Google, Microsoft, GitHub, Facebook or Amazon, register the app with the
provider and add it under `SecurityOptions:IdentityProviders`, keeping the credential in your secret
store:

```json
{
  "SecurityOptions": {
    "IdentityProviders": {
      "Google": { "ClientId": "your-client-id.apps.googleusercontent.com", "ClientSecret": "..." }
    }
  }
}
```

With a platform account, providers are managed on the platform's Security page instead. A provider
with no settings is off. See [Federated Sign-In](federated-sign-in.md) and each provider's setup page.

## 10) Where to Next?

- [Gotchas](gotchas.md): what the library leaves to you
- [IAMOptions Configuration](iam-options.md): full builder API reference
- [Authentication](authentication.md): sign-in, tokens, account switching
- [Authorization](authorization.md): CRUDX model, effective permissions
- [Services](services/index.md): all five service interfaces
- [Domains](domains/index.md): entity models and relationships
- [Security](security/index.md): key management, user context
