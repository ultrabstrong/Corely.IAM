# Host App Integration

Integrate the Corely.IAM.Web UI library into an ASP.NET Core host application.

## 1) Install Package

Reference the `Corely.IAM.Web` project or package. It depends on `Corely.IAM` transitively.

## 2) Register Services

```csharp
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddIAMWeb(options =>
{
    options.HomePath = "/"; // where sign in lands with nowhere better to go
});
builder.Services.AddIAMWebBlazor<MyIamLinks>(); // your IIamWebLinks
```

Call `AddIAMWeb()` and `AddIAMWebBlazor<TLinks>()` before `AddIAMServices()`. `TLinks` is the host's `IIamWebLinks`, which tells the components where each page lives; see [Hosting Pages](hosting-pages.md).

## 3) Register IAM Core Services

```csharp
var securityConfigProvider = new SecurityConfigurationProvider(builder.Configuration);
Func<IServiceProvider, IEFConfiguration> efConfig = sp =>
    new MsSqlEFConfiguration(connectionString, sp.GetRequiredService<ILoggerFactory>());

var iamOptions = IAMOptions.Create(builder.Configuration, securityConfigProvider, efConfig);
builder.Services.AddIAMServices(iamOptions);
```

See the [Corely.IAM setup guide](../../Corely.IAM/Docs/step-by-step-setup.md) for details on `IAMOptions` and database configuration.

## 4) Configure Middleware

Order matters: `UseIAMWebAuthentication()` must come before `UseHttpsRedirection()`. The package
sets no security headers, the Content-Security-Policy included, so set your own first;
[Security](security.md#security-headers) has a starting set.

```csharp
var app = builder.Build();
app.Use(async (context, next) =>
{
    context.Response.Headers.ContentSecurityPolicy = "..."; // and your app's other headers
    await next();
});
app.UseIAMWebAuthentication();
app.UseHttpsRedirection();
app.UseAntiforgery();
```

## 5) Map Endpoints

`MapStaticAssets()` with `WithStaticAssets()` fingerprints IAM.Web's CSS and scripts, so a browser
never keeps an old copy after an upgrade.

```csharp
app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.MapRazorComponents<App>()
    .WithStaticAssets()
    .AddInteractiveServerRenderMode();
```

The package has no routed Blazor pages, so its assembly is not added to the router or to `AddAdditionalAssemblies`. `MapRazorPages()` maps its authentication pages. `AddInteractiveServerRenderMode` enables Blazor Server interactivity for the host's shells.

## 6) Write the Page Shells

One short page per component, at the host's paths. [Hosting Pages](hosting-pages.md) has the shell,
the `AccountScope` guard and the `IIamWebLinks` implementation.

## 7) Include Static Assets

CSS is auto-served from `_content/Corely.IAM.Web/`. Reference it in your layout:

```html
<link rel="stylesheet" href="_content/Corely.IAM.Web/css/iam-web.css" />
```

## 8) Configure appsettings

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=CorelIAM;Trusted_Connection=True;"
  },
  "Security": {
    "SystemKey": "your-hex-key-from-devtools"
  },
  "SecurityOptions": {
    "AuthTokenTtlSeconds": 3600,
    "AuthSessionTtlSeconds": 604800,
    "PasskeyRelyingPartyId": "example.com",
    "PasskeyRelyingPartyName": "Example"
  },
  "Database": {
    "Provider": "mssql"
  }
}
```

Passkeys need `PasskeyRelyingPartyId`, the site's host name (or a parent of it), and a name users
see in their passkey list. Leave them out and the passkey sections stay hidden. With a platform
account the two come from its Security page instead, like every security setting. See
[Two Factor Authentication](../../Corely.IAM/Docs/mfa.md#passkeys).

## Your Own Blazor Pages

Blazor Server keeps one DI scope per browser tab, for as long as the tab is open. A component that
injects IAM services keeps one `DbContext` for that long: it returns rows it already loaded instead of
what the database holds now, and two components loading at once fail with "A second operation was
started on this context instance". Two rules avoid both:

1. A component that calls services inherits `OperationComponentBase` (or one of the
   [base classes](base-classes.md), which do) and runs each action through `InOperationAsync`, taking
   what it needs from the provider it is handed. Each action gets a scope of its own, signed in and
   disposed when it ends. A component that cannot take a base class injects `IOperationScopes` and
   calls `RunAsync` the same way.
2. Such a component never uses `@inject` or `[Inject]` for a scoped service that reaches the database,
   and never keeps one in a field, because both outlive the action. Singletons, framework services and
   `IAccountDisplayState` stay injected.

A component that only renders what it is given needs neither. A layout that only shows who is signed
in may keep `IBlazorUserContextAccessor` injected.
## Simple Apps

An app that uses IAM for sign-in only (users without accounts, or one shared account) usually
wants the sign-in pages and none of the management portal. See
[Usage Shapes](../../Corely.IAM/Docs/usage-shapes.md) for the IAM side.

**Write only the shells you need.** Nothing is routed until the host writes a shell, so an app that
wants only sign in writes none, and can register `AddIAMWebBlazor()` without links as long as it
renders no component that links to another IAM page.

**Or compose your own profile page.** The `Profile` component needs links; its sections do not:

```razor
<TotpSection Revision="_revision" OnStatusChanged="ReloadAsync" OnRecoveryCodesIssued="codes => _issuedCodes = codes" />
<PasskeySection Revision="_revision" OnStatusChanged="ReloadAsync" OnRecoveryCodesIssued="codes => _issuedCodes = codes" />
<RecoveryCodesSection Revision="_revision" IssuedCodes="_issuedCodes" OnStatusChanged="ReloadAsync" />
<PasswordSection HasBasicAuth="_hasBasicAuth" HasLinkedIdentity="_linkedIdentities.Count > 0" Revision="_revision" OnStatusChanged="ReloadAsync" />
<LinkedIdentitiesSection LinkedIdentities="_linkedIdentities" OnStatusChanged="ReloadAsync" />
```

`IFederatedIdentityService.GetAuthMethodsAsync()` supplies the values. `ReloadAsync` bumps `_revision` so the second factor sections reload after any change, and `_issuedCodes` carries the recovery codes issued with a first second factor to the section that shows them.

**Replace the sign-in layout.** The pages render inside `Pages/Shared/_AuthLayout.cshtml`, which
carries this package's name and a Create Account link. An app file at the same path takes
precedence. Keep loading the busy-state script, or submit buttons stop disabling while a post is in
flight:

```html
<script src="/_content/Corely.IAM.Web/js/form-busy.js"></script>
```

**Point the sign up notice at your own terms.** Sign up, and the identity provider buttons on sign in
(which sign a new person up), show "By signing up, you agree to our Terms of Use and Privacy Policy",
linking to this package's `/terms` and `/privacy` pages. An app file at
`Pages/Authentication/_SignUpTerms.cshtml` replaces it with your own wording and links; an empty one
hides it.

Your own layout's `[Authorize]` pages send an anonymous visitor to `/signin` through the
`RedirectToLogin` component, with the page they asked for as the return URL:

```razor
<AuthorizeRouteView RouteData="routeData" DefaultLayout="typeof(MyLayout)">
    <NotAuthorized><RedirectToLogin /></NotAuthorized>
</AuthorizeRouteView>
```

Working examples: `Corely.IAM.Demos.UsersOnly` and `Corely.IAM.Demos.SharedAccount`.

## What AddIAMWeb() Registers

| Service | Lifetime | Purpose |
|---------|----------|---------|
| Razor Pages | none | Pre-authentication page routing |
| `IHttpContextAccessor` | Singleton | HTTP context for cookie management |
| `IAuthCookieManager` | Singleton | Set/delete auth cookies (HttpOnly, Secure, SameSite=Lax) |
| `IUserContextClaimsBuilder` | Singleton | Maps `UserContext` to `ClaimsPrincipal` |
| Cookie Authentication | none | ASP.NET Core cookie auth with `/signin` and `/signout` paths |
| Authorization | none | ASP.NET Core authorization middleware |
| `IHumanVerifier` | Scoped | Bot check on sign up; passes everything unless the host registers its own. See [Security](security.md#human-check) |

## What AddIAMWebBlazor<TLinks>() Registers

| Service | Lifetime | Purpose |
|---------|----------|---------|
| `IBlazorUserContextAccessor` | Scoped | Cached user context for Blazor components |
| `IOperationScopes` | Scoped | A signed in DI scope per user action, for Blazor components |
| `AuthenticationStateProvider` | Scoped | Blazor auth state derived from `UserContext` |
| `IAccountDisplayState` | Scoped | Account name display + change notifications for the host's navigation |
| `IIamWebLinks` | Singleton | The host's links, with `AddIAMWebBlazor<TLinks>()` only |
| Cascading Auth State | none | Propagates auth state to all Blazor components |

## What UseIAMWebAuthentication() Adds

Middleware pipeline in order:

1. **CorrelationIdMiddleware**: assigns `X-Correlation-ID` header, enriches Serilog context
2. **AuthenticationTokenMiddleware**: reads `authentication_token` cookie, validates JWT, sets `UserContext` + `ClaimsPrincipal`
3. **UseAuthentication()**: ASP.NET Core authentication
4. **UseAuthorization()**: ASP.NET Core authorization

No security headers. The host sets those; see [Security](security.md#security-headers).

## Complete Example

See `Corely.IAM.WebApp/Program.cs` for the reference host implementation.
