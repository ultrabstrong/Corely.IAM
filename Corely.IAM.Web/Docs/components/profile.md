# Profile

## Profile

**Parameters**: none. Not account scoped, so its shell needs no `AccountScope`.

Self-service user profile page. No permission gates: any authenticated user can access their own profile.

**Base class**: `EntityPageBase`

**Features:**

### Profile Section
- **Edit fields**: username, email (toggleable edit mode)
- **Email change**: asks for the current password, and a second factor through `SecondFactorInput` when the user has one. A user with no password signs in again with a linked identity first, and comes back to the edit form
- **Pending change**: with a link sender, a confirmed email stays in use and the page says a link was sent to the new one
- **Delete account**: confirmation modal, redirects to `/signout`

### Accounts Section
- Lists the accounts the user belongs to from `UserContext.MemberAccounts` (in-memory, no server call), so a platform member never sees Leave on an account they only entered
- Paginated (10 per page)
- **View**: navigates to account detail
- **Leave**: confirmation modal, removes user from account, redirects to `/select-account`
- Only displayed when the user belongs to at least one account

### Authenticator App Section (`TotpSection`)
- **Disabled state**: shows "Set Up Authenticator App"; a user who already has a passkey proves it is them in `SecondFactorModal` first
- **Setup phase**: QR code (via JS interop with qrcodejs), secret display and confirmation input
- **Enabled state**: disable with code confirmation
- Uses `IMfaService` for enable/confirm/disable

### Passkeys Section (`PasskeySection`)
- Shown while the host has a passkey domain, or the user still has passkeys
- A `table-cards` list of the user's passkeys: name, added, last used, with rename and remove
- **Add**: straight to the browser's passkey prompt through `passkey.js`; the passkey is named "Passkey 1" (the lowest free number) and renamed from its row. A user who already has a second factor proves it in `SecondFactorModal` first
- **Remove**: asks for a second factor in `SecondFactorModal` (a code, a recovery code or a passkey)
- **Default factor**: with both an authenticator app and a passkey, each card's header shows `DefaultSecondFactor`: a "Default 2FA" badge on the one sign in offers first, and "Set as default 2FA" on the other
- Uses `IRegistrationService`, `IRetrievalService`, `IModificationService`, `IDeregistrationService` and `IMfaService`

### Recovery Codes Section (`RecoveryCodesSection`)
- Shown while the user has any second factor
- Remaining count, and "Regenerate Recovery Codes", which asks for a second factor in `SecondFactorModal`, replaces the set and shows the new codes once
- Shows the codes issued with the first second factor too: `TotpSection` (once confirmed) and `PasskeySection` raise `OnRecoveryCodesIssued`, and the page passes them to `IssuedCodes`

### Password Section
- **Has password**: "Password is set" with "Change Password", plus "Remove Password" when an identity provider is linked
- **No password (identity providers only)**: "Set Password" form (new password + confirm)
- Change and remove ask for the current password, and every form asks for a second factor through `SecondFactorInput` when the user has one
- Set calls `IRegistrationService.RegisterPasswordAsync()`, change calls `IModificationService.ModifyPasswordAsync()`, remove calls `IDeregistrationService.DeregisterBasicAuthAsync()`

### Linked Identities Section
- One row per enabled identity provider, with the linked email or "Not linked"; hidden when no provider is on
- **Link**: a full page round trip through `/signin/start/{provider}?purpose=link`, back to this page
- **Unlink**: confirmation modal, calls `IFederatedIdentityService.UnlinkFederatedIdentityAsync()`
- Takes `LinkedIdentities` from `IFederatedIdentityService.GetAuthMethodsAsync()`

### Where You're Signed In (`SessionsSection`)
- A `table-cards` list of the user's active sessions from `IAuthenticationService.ListSessionsAsync()`: the device ("Chrome on Windows"), the app's name above it for an app session, the IP address, the account, when it signed in, when it was last active and when it expires, with a "This device" badge
- The IP address column shows only while the platform records addresses (`RecordSessionIpAddress`)
- **Sign out** on each row (`RevokeSessionAsync`) and **Sign out everywhere else** (`RevokeOtherSessionsAsync`), each through `ConfirmModal`. Signing out this device signs the browser out
- An app's session ends at its next renewal or API call

### Encryption/Signing Panel
- User's symmetric encryption provider
- User's asymmetric encryption provider
- User's asymmetric signature provider
- **Rotate key** on each tab calls `RotateCurrentUserKeyAsync(keyType)` and reloads the providers

### Default Second Factor (`DefaultSecondFactor`)
- In the authenticator app and passkey card headers; shows nothing unless the user has both
- The default shows a badge; the other a "Set as default 2FA" button, which saves the choice through `IMfaService.ModifyPreferredSecondFactorAsync`

### Second Factor Modal (`SecondFactorModal`)
- Opened by an action that needs the second factor again (`Show(title, message, confirmText, proceed)`): the passkey, authenticator app and recovery code sections
- Offers the user's own factors through `SecondFactorInput`, and Continue only while a code box shows; `proceed` gets the code or the assertion and returns an error to keep the modal open with it, or null to close

### Second Factor Input (`SecondFactorInput`)
- Used inside `SecondFactorModal`, in the password section's forms, and in the account key proof in `EncryptionSigningPanel`
- Leads with the user's real factors: "Use a passkey" when they have one, an "Authenticator code" box when they have an app
- A recovery code sits behind "Use a recovery code instead", which notes that it uses up a code; it stays available for someone who lost the device holding their only factor
- Shows nothing when the user has no second factor; otherwise a code box, and "Use a passkey" when they have one
- "Use a passkey" calls `IMfaService.StartPasskeyReauthenticationAsync()`, runs the browser prompt, and raises `OnPasskeyAssertion` so the caller submits with the assertion
- The sections share a `Revision` the profile bumps after any change, so each reloads its status

**Behavior:**
- No authorization gates; this is a self-service page
- Deleting user calls `DeregisterUserAsync()` and redirects to sign-out
- Leaving account calls `DeregisterUserFromAccountAsync(new DeregisterUserFromAccountRequest(UserContext.User.Id, accountId))` and redirects to account selection
- Key providers loaded asynchronously from `IRetrievalService`
- Dashboard button (`IIamWebLinks.Dashboard`) only shown when `UserContext?.CurrentAccount != null`; each account in the list links to `IIamWebLinks.Account`
