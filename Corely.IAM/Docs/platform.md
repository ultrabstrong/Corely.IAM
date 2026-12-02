# Platform Account

A platform account lets the people who run an application administer every account in it: provision
what customers can't give themselves, look into a customer account to help, or manage accounts as a
whole. It is optional. An application that never bootstraps one behaves exactly as before.

## What it is

The platform account is an ordinary account with one difference: `Account.IsPlatformAccount` is
`true`. It has users, roles, groups, permissions and invitations like any other account. There is at
most one, and only the bootstrap command creates it.

A **platform member** is any member of that account. What a platform member can do comes entirely
from their roles there, the same way access works in every account. Two rules make those roles reach
other accounts:

1. **Platform permissions apply everywhere.** Acting in any account, a user holds their permissions in
   that account plus their permissions in the platform account. Every check (`IsAuthorizedAsync`, the
   `CanGrant*` methods, the grantable lookups) sees both. A platform member who also belongs to a
   customer account keeps what they hold there too.
2. **Account Read in the platform account opens every account.** A platform member holding Read on
   `account` (on every resource) sees every account in the account list and can switch into any of
   them without being a member. They do not appear in that account's user list. Without it, their
   platform permissions only apply in accounts they already belong to.
   `UserContext.AvailableAccounts` still holds only their memberships plus the account they are in,
   so a host deciding whether to offer an account switch asks `ListAccountsAsync`, as the IAM.Web
   nav bar does. `UserContext.EnteredAsPlatformMember` is `true` in an account they entered this way,
   and `UserContext.MemberAccounts` leaves that account out.

Because a platform member's access is ordinary permissions, the rest of IAM needs no special cases:
the grant only what you hold rule bounds what platform members can hand out, and a slim role gives a
slim reach.

## The account support group

The platform account's owner holds full access on every registered resource type. Keep that owner
for rare use: day to day work goes to the **Account Support Group**, which the platform account
always has.

| Role | Permissions in the platform account | Can, in any account |
|------|-------------------------------------|---------------------|
| Owner Role (bootstrapped user) | Full access on every type | Everything |
| Account Viewer Role | Read on every type whose support actions include Read | See every account and everything in it, change nothing |
| Account Setup Role | Each type's other support actions | Only the changes the registered types allow support, such as approving a grant |

Both roles are in the group, so adding a platform member to the group is all it takes. Each type's
support actions come from its registration ([Resource Types](resource-types.md)): Read by default
when the owner can read, nothing on `account_secret_keys` or the platform settings types, and more
only where a host or library calls `SetSupportActions`.

Bootstrap creates the group and both roles, and every start of an application calling
`AddIAMServices` completes them: each role is given exactly the permissions its types call for and
loses any other, both roles are system defined, and the group is put back with both roles if either
was taken out or the group deleted. A role with the same name that was built by hand is adopted.
Anything a platform member needs beyond that goes in a role of its own; the support roles are not
the place for it.

Other roles work as anywhere else. The owner can build any role, and a slim role gives a slim reach.

## Enabling it

### 1. Bootstrap once

Run the migration CLI's bootstrap command against the application's database, after `db migrate`:

```powershell
$env:CORELY_IAM_DB_PROVIDER = "MsSql"
$env:CORELY_IAM_DB_CONNECTION = "<connection string>"
$env:CORELY_IAM_SYSTEM_KEY = "<the application's system key>"
corely-iam-db platform bootstrap --email owner@example.com --secrets .\platform-owner.txt `
    --settings ..\MyApp\appsettings.json
```

It creates, in one go:

- a dedicated owner user (`platform-owner` unless `--username` says otherwise) with a generated 32
  character password and two factor sign in already enrolled;
- the account (`Platform` unless `--account-name` says otherwise), flagged as the platform account,
  with that user as its owner;
- full access on every IAM resource type for the account's Owner role;
- the [account support group](#the-account-support-group) and its two roles;
- the platform's security settings, from `--settings` or `--use-defaults`. Exactly one is required;
  see [where security settings come from](#where-security-settings-come-from).

The owner's username, password, authenticator secret, setup URI and recovery codes go to the file
named by `--secrets`. The command refuses to run without it, refuses a file that already exists, and
prints nothing secret. Add the secret to an authenticator app, store the file somewhere safe, and
delete it. Running the command again reports that the platform account exists and changes nothing.

The system key must be the application's own: IAM encrypts each user's keys with it, so an owner
created under any other key cannot sign in.

### 2. Let startup finish it

The CLI does not load the application, so it cannot know the resource types the application
registers (`grant`, `extraction` and so on). Every time an application calling `AddIAMServices` starts,
a hosted service gives the platform Owner role full access on any registered type it is missing, and
completes the account support group from the registered types' support actions. Most starts this
finds everything in place; a type registered later is picked up on the next start. Nothing happens
when there is no platform account.

The work runs in one transaction. Two applications on one database, such as a web app and a worker,
start together and both find the same rows missing; the one that commits second fails on the
first's rows, and tries once more, which finds everything in place. Only a second failure is logged
as an error.

The Owner role's part is also available as `IPlatformService.CompletePlatformOwnerPermissionsAsync()`.

## Using it

1. **Sign in as the platform owner** with the generated password and an authenticator code.
2. **Invite platform admins.** They sign up as ordinary users first, then accept an invitation to the
   platform account, exactly as for any account.
3. **Add them to the Account Support Group,** or give them roles of your own. The owner can only
   hand out what it holds, which is everything; a platform admin with a slim role can only hand out
   that slim set.
4. **Work in a customer account.** A platform admin with Account Read picks the account from the
   account list and switches into it. Pages work as they do for the account's own members, limited
   to what the platform roles allow. The Your access panel marks each role that comes from the
   platform account.

## Protections

- **The platform account cannot be deleted.** Deregistering it returns `PlatformAccountError`, under
  system context too.
- **There is only one,** created only by bootstrap; nothing in the API sets or clears the flag.
- **Platform members sign in with two factor.** Entering the platform account, or entering an account
  through platform reach, needs a second factor: an authenticator app or a passkey. Signing in to it,
  switching to it and renewing a token in it return `TwoFactorRequiredError` otherwise. A member who
  removes their last second factor loses access at the next renewal. Members of an ordinary account
  are unaffected.
- **The Owner role keeps the usual rule:** the platform account always has at least one owner.
- **Ordinary accounts are unaffected.** Their owners' "Account : Full Access" still means "this
  account". Only permissions held in the flagged account reach other accounts.
- **Customers see what platform members did.** A platform member acting in an account they do not
  belong to is recorded in the [audit log](auditing.md) as a platform member, in that account, as far
  as the account's own audit settings choose. An account that switches platform members off gets
  nothing recorded for them.

## Platform settings

The platform account holds the platform settings. Each area has its own resource type, so a thin role
can be given one area without the others: Read on the type shows the area, Update changes it. Only a
grant held in the platform account counts.

| Area | Type | Holds |
|------|------|-------|
| Audit | `platform_audit_settings` (`PlatformSettings.RESOURCE_TYPE`) | Whether auditing is on, the longest retention, the actions accounts may record, what is recorded for system context and outside any account |
| Security | `platform_security_settings` (`SecurityPolicy.RESOURCE_TYPE`) | Password rules, lockout, token lifetimes, two factor, identity providers. See [below](#where-security-settings-come-from) and [Federated Sign-In](federated-sign-in.md) |

A platform member holding Read on `audit` there reads every entry, and Delete on `audit` there
purges any account's entries and those outside any account. See [Auditing](auditing.md).

Corely.IAM.Web shows each area as a page at a path the host chooses, listing only the areas the user
can read. A host or a library adds its own area as a page with its own resource type; see Corely.IAM.Web's
[platform settings components](../../Corely.IAM.Web/Docs/components/audit.md#platform-settings).

## Where security settings come from

Password rules, lockout, token lifetimes, the two factor settings and the passkey domain come from one of two places:

| The host has | Values come from |
|--------------|------------------|
| No platform account | Configuration: `SecurityOptions` and `PasswordValidationOptions` |
| A platform account | The platform's security settings. Configuration is ignored |

Bootstrap writes the platform's security settings, so a platform account always has them. A platform
member holding Update on `platform_security_settings` changes them on the Security page, or in code
under system context:

```csharp
var current = (await platformService.GetSecuritySettingsAsync()).Settings!;
await platformService.UpdateSecuritySettingsAsync(current with { MaxLoginAttempts = 3 });
```

Every instance picks up a change within `AuditOptions.SettingsCacheTtlSeconds` (30 by default). A
stricter password rule applies the next time a password is set, never to a stored password.

| Setting | Default | Range | Configuration key |
|---------|---------|-------|-------------------|
| Password minimum length | 8 | 3 to 64 | `PasswordValidationOptions:MinimumLength` |
| Password maximum length | 128 | 64 to 256 | `PasswordValidationOptions:MaximumLength` |
| Require uppercase, lowercase, digit | on | | `PasswordValidationOptions:RequireUppercase`, `RequireLowercase`, `RequireDigit` |
| Require symbol | off | | `PasswordValidationOptions:RequireNonAlphanumeric` |
| Failed sign ins before lockout | 5 | 3 to 20 | `SecurityOptions:MaxLoginAttempts` |
| Lockout length | 900 seconds | 60 to 86400 | `SecurityOptions:LockoutCooldownSeconds` |
| Sign in token lifetime | 3600 seconds | 300 to 86400, and no longer than either session lifetime or idle timeout | `SecurityOptions:AuthTokenTtlSeconds` |
| Session lifetime | 604800 seconds | 3600 to 7776000 | `SecurityOptions:AuthSessionTtlSeconds` |
| Idle timeout | 86400 seconds | 300 to 7776000 | `SecurityOptions:AuthSessionIdleTimeoutSeconds` |
| App session lifetime | 7776000 seconds (90 days) | 3600 to 31536000 | `SecurityOptions:NativeSessionTtlSeconds` |
| App idle timeout | 2592000 seconds (30 days) | 300 to 7776000, and no longer than the app session lifetime | `SecurityOptions:NativeSessionIdleTimeoutSeconds` |
| Record the IP address each session is used from | on | | `SecurityOptions:RecordSessionIpAddress` |
| Refresh reuse grace | 30 seconds | 0 to 120 | `SecurityOptions:RefreshReuseGraceSeconds` |
| Two factor prompt timeout | 300 seconds | 60 to 900 | `SecurityOptions:MfaChallengeTimeoutSeconds` |
| Recovery codes per user | 10 | 5 to 20 | `SecurityOptions:RecoveryCodeCount` |
| API keys | off | | `SecurityOptions:ApiKeysEnabled` |
| API keys in the platform account | off | | `SecurityOptions:PlatformAccountApiKeysEnabled` |
| Longest API key secret lifetime | 365 days | 1 to 3650 | `SecurityOptions:ApiKeyMaxLifetimeDays` |
| Resource types API keys act on | none | registered types | `SecurityOptions:ApiKeyResourceTypes` |
| Require a confirmed email | on, while the host registers an `IEmailVerificationSender` | | `SecurityOptions:RequireVerifiedEmail` |
| Confirmation link lifetime | 1800 seconds | 300 to 86400 | `SecurityOptions:EmailVerificationTtlSeconds` |
| Wait between confirmation links | 60 seconds | 30 to 900 | `SecurityOptions:EmailVerificationResendSeconds` |
| Passkey domain | none, so no passkeys | a host name, up to 253 characters | `SecurityOptions:PasskeyRelyingPartyId` |
| Passkey name shown to users | none; required with a domain | up to 100 characters | `SecurityOptions:PasskeyRelyingPartyName` |

The app lifetimes apply to sessions a native app holds through the OpenID Provider (Corely.IAM.Web's
`MapIAMOpenIdEndpoints`); browser and API key sessions keep the session lifetime and idle timeout. An
IP address is personal data in many places: with the setting off, no session stores one, and users no
longer see them in their list of sessions.

A key's permissions on any type outside the API key resource types are ignored, so removing a type takes it
from every key at once. A role can still grant such a type, because a role also applies to people, so
nothing refuses it: the key's page lists it as ignored, with the role or group it came from. See [API keys](authentication.md#api-keys).

The limits are constants on `SecurityPolicy`, such as `SecurityPolicy.MAX_LOGIN_ATTEMPTS_MIN`.
Configuration is checked against them in `AddIAMServices`, so an out of range value stops any host
using IAM, whether a web app, a console tool or a host that is built but never started. A save outside
them returns `ValidationError`. A minimum password length below 8 suits a demo, not production.

Startup logs a warning when configuration still carries any of these keys alongside saved settings,
naming the keys to remove. It also warns when a platform account has no saved settings, which happens
only for one bootstrapped before this rule existed: configuration applies to it until someone saves
the Security page. `ISecurityPolicyProvider.GetPolicyAsync()` returns the settings in force, from
whichever place they come from.

## API

| Member | Purpose |
|--------|---------|
| `Account.IsPlatformAccount` | Marks the platform account |
| `IPlatformService.BootstrapPlatformAsync(BootstrapPlatformRequest)` | What the CLI command runs; returns the owner's credentials |
| `IPlatformService.CompletePlatformOwnerPermissionsAsync()` | Gives the platform Owner role any missing full access rows; returns how many it added |
| `Group.ACCOUNT_SUPPORT_GROUP_NAME`, `Role.ACCOUNT_VIEWER_ROLE_NAME`, `Role.ACCOUNT_SETUP_ROLE_NAME` | The support group's and roles' names |
| `IPlatformService.GetSecuritySettingsAsync()` | The security settings in force; needs Read on `platform_security_settings` in the platform account |
| `IPlatformService.UpdateSecuritySettingsAsync(SecurityPolicy)` | Saves them; needs Update there. `NotFoundError` without a platform account |
| `IPlatformService.GetIdentityProvidersAsync()` | Every identity provider's settings, credentials left out; needs Read on `platform_security_settings` |
| `IPlatformService.UpdateIdentityProviderAsync(UpdateIdentityProviderRequest)` | Saves one provider, encrypting a new credential; needs Update there. `NotFoundError` without a platform account |
| `IPlatformService.CountSoleSignInUsersAsync(IdentityProviderType)` | How many users can sign in only with that provider; needs Read there |
| `IPlatformService.CountPasskeyOnlyUsersAsync()` | How many users have a passkey as their only second factor, so would be left with recovery codes if the passkey domain changed; needs Read there |
| `ISecurityPolicyProvider.GetPolicyAsync()` | The security settings in force, with no permission check, for code that applies them |
| `EffectiveRole.ViaPlatformAccount` | True when a role in effective permissions comes from the platform account |
| `DeregisterAccountResultCode.PlatformAccountError` | Refusal to delete the platform account |
