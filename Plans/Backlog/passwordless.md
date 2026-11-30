# Passwordless sign in and sign up with a passkey

**Status:** backlog. Not started; picked up when the owner is ready. Moves to `Plans/New/` when it is.

A user signs in with a passkey alone, with no password first, and a new user can sign up with only a
passkey. Both ship together in one plan. Passkeys as a second factor already shipped
(`Plans/Completed/passkeys.md`, Corely.IAM 8.0.0 and Corely.IAM.Web 12.0.0), and every passkey it
creates was made ready for this, so sign in needs almost nothing new underneath. Sign up is the larger
half, because a user with no password changes how recovery and proving it is you work.

Federated sign in is the precedent throughout: those users already sign in and sign up without a
password, and the rules that keep them safe (a last method that cannot be removed, a fresh sign in to
prove it is you) are the ones a passkey only user needs too.

## A. What already exists

1. **Every passkey is discoverable.** `WebAuthnProvider.CreationOptionsJson` sets `residentKey`
   required, so the browser can offer a passkey without being told who is signing in.
2. **Every user with a passkey has a user handle.** `UserEntity.WebAuthnUserHandle`, 32 random bytes,
   unique, never the user's id or username, sent as `user.id` at creation. A discoverable assertion
   returns it as `userHandle`, which names the user.
3. **The user verified flag is stored.** `PasskeyEntity.IsUserVerified`, refreshed on every use, and
   `AuthenticatorData.UserVerified` on each assertion.
4. **The checks are done.** `WebAuthnProvider.CheckAssertion` verifies type, challenge, origin (exact
   host), domain hash, user present, credential, signature and sign counter.
   `PasskeyAssertion.IsSignedBy`, `AuthenticatorData.Failure`, `SignedBytes` and `AdvancesSignCount`
   are each unit tested.
5. **The browser half exists.** `passkey.js` `get` turns request options into the browser's buffers
   and the assertion back into `PasskeyAssertion`; `VerifyMfa` already posts an assertion through a
   form with antiforgery.
6. **The tail of sign in is shared.** `AuthenticationService.FinishSignInAsync` and
   `GenerateAuthTokenAndSetContextAsync` take a known user through email confirmation, account
   selection, the platform member rule and token issue. Password and federated sign in both end there.
7. **Users without a password exist.** Federated only users have no `BasicAuth`.
   `DeleteBasicAuthResultCode.LastAuthMethodError` and `UnlinkFederatedIdentityResultCode.LastAuthMethodError`
   stop a user removing their last way in.
8. **The relying party is a security setting.** `SecurityPolicy.PasskeyRelyingPartyId` and `Name`, from
   appsettings without a platform account and the platform settings table with one.

## B. Sign in

1. **`IAuthenticationService.StartPasskeySignInAsync(StartPasskeySignInRequest)`** returns request
   options with an empty `allowCredentials`, so the browser lists every passkey it holds for the site.
   The request carries the device id, as `SignInRequest` does.
2. **`IAuthenticationService.SignInWithPasskeyAsync(SignInWithPasskeyRequest)`** takes the assertion
   (and the device id and optional account id) and returns a `SignInResult`, so the Web layer handles
   it like any other sign in.
3. **Finding the user.** Look up the passkey by `CredentialId`, then require the assertion's
   `userHandle` to equal that user's `WebAuthnUserHandle`. A missing handle is refused here, unlike the
   second factor path, because nothing else names the user.
4. **The challenge has no user yet.** `PasskeyChallengeEntity.UserId` is required today. Make it
   nullable with a `PasskeyChallengePurpose.PasswordlessSignIn` purpose, consumed by its challenge text
   alone. One small migration for both providers, and the compiled models.
5. **User verification decides the second factor.** A passkey that verified the user (biometric or
   PIN) is something you have and something you are or know, so it is both factors: no MFA challenge.
   One that only saw presence (a bare tap) is one factor: return `MfaRequiredChallenge` and let the
   user finish with TOTP or another passkey, as after a password today.
6. **Lockout and refusals.** A failed passkey sign in counts toward the user's lockout like a wrong
   password once the user is known; an unknown credential reveals nothing and counts toward nothing.
   Locked, unconfirmed and deleted users answer as they do for a password.
7. **The platform member rule.** A platform member who signs in with a verified passkey meets the two
   factor rule; one with an unverified passkey must still pass the second factor step.
8. **A setting turns it on.** `SecurityPolicy.AllowPasswordlessSignIn`, configurable from appsettings
   or the platform settings like the relying party, off by default. It needs a relying party.
   Turning it off later leaves passkeys working as a second factor.

## C. Sign up

1. **A registration path without a password.** `RegisterUserRequest` takes a password today. Add
   `IRegistrationService.StartPasskeySignUpAsync(StartPasskeySignUpRequest)` (username, email) and
   `RegisterUserWithPasskeyAsync(RegisterUserWithPasskeyRequest)` (the attestation), creating the user
   and the passkey in one unit of work, with no `BasicAuth`.
2. **Holding the details between the two calls.** The username and email have to survive the browser
   prompt without creating a user. Either the challenge row carries them (it has no user yet), or the
   Web layer seals them in a Data Protection cookie as federated sign in seals its correlation.
3. **The same gates as sign up today.** The bot check (`IHumanVerifier`), username and email
   validation, `EmailInUseError` and the squatting rules of email verification, and the email
   confirmation that follows.
4. **The passkey must verify the user.** Sign up requires the user verified flag, since this passkey
   is the account's only way in and must stand as both factors.
5. **Recovery codes are issued at sign up**, as with the first second factor today, and shown in the
   recovery codes modal.

## D. Recovery and proving it is you

1. **Proving it is you needs a passkey route.** `ReauthenticationProvider.VerifyIdentityAsync` asks
   for the current password, or a fresh federated sign in, and answers `NoReauthenticationMethodError`
   for anyone else. A passkey only user would hit that on revealing a key, deleting the account and
   so on. A verified passkey assertion has to count as identity there.
2. **Losing the only passkey is the hard case.** A federated user leans on the provider's recovery;
   a passkey only user has nothing like it. Options, not yet decided:
   1. Let a recovery code sign the user in on its own, as a recovery path, then make them add a new
      passkey or set a password before anything else.
   2. Extend password recovery (`IPasswordRecoveryService`) so the emailed link lets a passkey only
      user add a passkey or set a first password. Check whether completing a recovery already works
      for a user with no `BasicAuth`.
   3. Both, with the email route as the main one.
3. **The last passkey cannot be removed** while it is the user's only way in, mirroring
   `LastAuthMethodError`. `DeregisterPasskeyResultCode` gains it.
4. **Adding a password later** is `RegisterPasswordAsync`, which already exists for federated only
   users, and asks for a second factor through `SecondFactorModal`.

## E. Web

1. **Sign in page.** A "Sign in with a passkey" button, and `autocomplete="username webauthn"` on the
   username box with conditional mediation, so the browser suggests passkeys as the user types. The
   button calls `get` straight from the click (Safari needs the gesture); it posts the assertion with
   antiforgery, never a GET.
2. **Sign up page.** A "Sign up with a passkey" choice beside the password form, shown while the
   setting is on.
3. **`passkey.js`** gains a conditional `get` and a `create` for sign up.
4. **Profile.** A passkey only user sees "Set a password" (it exists for federated only users), and the
   remove button on their last passkey explains why it is refused.

## F. Open questions for the owner

1. **Recovery:** option 1, 2 or 3 in D2?
2. **An unverified passkey at sign in:** fall back to the second factor step (B5), or refuse
   passwordless sign in without user verification?
3. **Sign up details:** carried on the challenge row or in a sealed cookie (C2)?
4. **Should passwordless sign up have a setting of its own**, separate from passwordless sign in?

## G. Tests

Per tier, as `CLAUDE.md` places them:

1. **Unit.** The user lookup by credential and handle, the user verified rule, the challenge without a
   user, the last passkey rule, the new result code mappings, the setting's validation, and bUnit for
   the sign in button, the sign up choice and the profile's last passkey state.
2. **Integration.** The nullable challenge column on both providers, and creating a user with a
   passkey and no `BasicAuth` in one unit of work.
3. **Functional.** The sign in and sign up endpoints, antiforgery, and the redirects into email
   confirmation and account selection.
4. **Browser.** Sign up with a passkey, sign out, sign in with only the passkey; and the autofill
   suggestion, on the virtual authenticator.
5. **`CrossAccountCoverageTests`** exemptions for the new methods, which act before any account.

## H. Docs and releasing

1. `mfa.md` (or a new `passwordless.md`), `authentication-service.md`, `registration.md`,
   `result-codes.md`, `platform.md` for the setting, and Corely.IAM.Web's `authentication-flow.md`.
2. A minor version of Corely.IAM and Corely.IAM.Web if everything is additive; the nullable column is a
   migration, so the compiled models and the migration CLI move with it.
