using System.Security.Cryptography;
using Corely.Common.Extensions;
using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.ApiKeys.Models;
using Corely.IAM.ApiKeys.Models.Extensions;
using Corely.IAM.ApiKeys.Providers;
using Corely.IAM.BasicAuths.Models;
using Corely.IAM.BasicAuths.Processors;
using Corely.IAM.EmailVerifications.Models;
using Corely.IAM.EmailVerifications.Processors;
using Corely.IAM.EmailVerifications.Providers;
using Corely.IAM.MfaChallenges.Entities;
using Corely.IAM.MfaChallenges.Extensions;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Processors;
using Corely.IAM.Platform.Providers;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Entities;
using Corely.IAM.Users.Models;
using Corely.IAM.Users.Models.Extensions;
using Corely.IAM.Users.Providers;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Services;

internal class AuthenticationService(
    ILogger<AuthenticationService> logger,
    IRepo<UserEntity> userRepo,
    IAuthenticationProvider authenticationProvider,
    IUserContextProvider userContextProvider,
    IUserContextSetter userContextSetter,
    IAuthorizationCacheClearer authorizationCacheClearer,
    IBasicAuthProcessor basicAuthProcessor,
    ISecondFactorProvider secondFactorProvider,
    IPasskeyProcessor passkeyProcessor,
    IRepo<MfaChallengeEntity> mfaChallengeRepo,
    ISecurityPolicyProvider securityPolicyProvider,
    IApiKeyAuthenticationProvider apiKeyAuthenticationProvider,
    ISessionTokenProvider sessionTokenProvider,
    IEmailVerificationProcessor emailVerificationProcessor,
    EmailVerificationRequirement emailVerificationRequirement,
    TimeProvider timeProvider
) : IAuthenticationService
{
    private readonly IEmailVerificationProcessor _emailVerificationProcessor =
        emailVerificationProcessor.ThrowIfNull(nameof(emailVerificationProcessor));
    private readonly EmailVerificationRequirement _emailVerificationRequirement =
        emailVerificationRequirement.ThrowIfNull(nameof(emailVerificationRequirement));
    private readonly ISessionTokenProvider _sessionTokenProvider = sessionTokenProvider.ThrowIfNull(
        nameof(sessionTokenProvider)
    );
    private readonly IApiKeyAuthenticationProvider _apiKeyAuthenticationProvider =
        apiKeyAuthenticationProvider.ThrowIfNull(nameof(apiKeyAuthenticationProvider));
    private readonly ILogger<AuthenticationService> _logger = logger.ThrowIfNull(nameof(logger));
    private readonly IRepo<UserEntity> _userRepo = userRepo.ThrowIfNull(nameof(userRepo));
    private readonly IAuthenticationProvider _authenticationProvider =
        authenticationProvider.ThrowIfNull(nameof(authenticationProvider));
    private readonly IUserContextProvider _userContextProvider = userContextProvider.ThrowIfNull(
        nameof(userContextProvider)
    );
    private readonly IUserContextSetter _userContextSetter = userContextSetter.ThrowIfNull(
        nameof(userContextSetter)
    );
    private readonly IAuthorizationCacheClearer _authorizationCacheClearer =
        authorizationCacheClearer.ThrowIfNull(nameof(authorizationCacheClearer));
    private readonly IBasicAuthProcessor _basicAuthProcessor = basicAuthProcessor.ThrowIfNull(
        nameof(basicAuthProcessor)
    );
    private readonly ISecondFactorProvider _secondFactorProvider = secondFactorProvider.ThrowIfNull(
        nameof(secondFactorProvider)
    );
    private readonly IPasskeyProcessor _passkeyProcessor = passkeyProcessor.ThrowIfNull(
        nameof(passkeyProcessor)
    );
    private readonly IRepo<MfaChallengeEntity> _mfaChallengeRepo = mfaChallengeRepo.ThrowIfNull(
        nameof(mfaChallengeRepo)
    );
    private readonly ISecurityPolicyProvider _securityPolicyProvider =
        securityPolicyProvider.ThrowIfNull(nameof(securityPolicyProvider));
    private readonly TimeProvider _timeProvider = timeProvider.ThrowIfNull(nameof(timeProvider));

    public async Task<SignInResult> SignInAsync(SignInRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        _logger.LogDebug("Signing in user {Username}", request.Username);

        var userEntity = await _userRepo.GetAsync(u => u.Username == request.Username);
        if (userEntity == null)
        {
            _logger.LogDebug("User {Username} not found", request.Username);
            return SignInResult.Failed(SignInResultCode.UserNotFoundError, "User not found");
        }

        if (userEntity.LockedUtc != null)
        {
            var cooldownExpiry = userEntity.LockedUtc.Value.AddSeconds(
                (await _securityPolicyProvider.GetPolicyAsync()).LockoutCooldownSeconds
            );
            var now = _timeProvider.GetUtcNow().UtcDateTime;

            if (cooldownExpiry > now)
            {
                _logger.LogDebug("User {Username} is locked out", request.Username);
                return SignInResult.Failed(SignInResultCode.UserLockedError, "User is locked out");
            }

            userEntity.LockedUtc = null;
            userEntity.FailedLoginsSinceLastSuccess = 0;
        }

        var verifyResult = await _basicAuthProcessor.VerifyBasicAuthAsync(
            new(userEntity.Id, request.Password)
        );
        if (verifyResult.ResultCode != VerifyBasicAuthResultCode.Success || !verifyResult.IsValid)
        {
            var failNow = _timeProvider.GetUtcNow().UtcDateTime;
            userEntity.FailedLoginsSinceLastSuccess++;
            userEntity.TotalFailedLogins++;
            userEntity.LastFailedLoginUtc = failNow;

            if (
                userEntity.FailedLoginsSinceLastSuccess
                >= (await _securityPolicyProvider.GetPolicyAsync()).MaxLoginAttempts
            )
            {
                userEntity.LockedUtc = failNow;
            }

            await _userRepo.UpdateAsync(userEntity);

            _logger.LogDebug(
                "User {Username} failed to sign in (invalid password)",
                request.Username
            );

            return SignInResult.Failed(SignInResultCode.PasswordMismatchError, "Invalid password");
        }

        var successNow = _timeProvider.GetUtcNow().UtcDateTime;
        userEntity.TotalSuccessfulLogins++;
        userEntity.FailedLoginsSinceLastSuccess = 0;
        userEntity.LastSuccessfulLoginUtc = successNow;
        await _userRepo.UpdateAsync(userEntity);

        var secondFactors = await _secondFactorProvider.GetSecondFactorsAsync(userEntity.Id);
        if (secondFactors.Any)
        {
            _logger.LogDebug(
                "User {Username} has a second factor, creating MFA challenge",
                request.Username
            );
            return await CreateMfaChallengeAsync(
                userEntity.Id,
                request.DeviceId,
                request.AccountId,
                secondFactors
            );
        }

        var result = await FinishSignInAsync(
            userEntity,
            request.AccountId,
            request.DeviceId,
            "sign in"
        );

        if (result.ResultCode == SignInResultCode.Success)
        {
            _logger.LogDebug("User {Username} signed in", request.Username);
        }

        return result;
    }

    internal async Task<SignInResult> SignInVerifiedUserAsync(
        Guid userId,
        string deviceId,
        Guid? accountId
    )
    {
        var userEntity = await _userRepo.GetAsync(u => u.Id == userId);
        if (userEntity == null)
        {
            _logger.LogDebug("User {UserId} not found for federated sign in", userId);
            return SignInResult.Failed(SignInResultCode.UserNotFoundError, "User not found");
        }

        if (userEntity.LockedUtc != null)
        {
            var cooldownExpiry = userEntity.LockedUtc.Value.AddSeconds(
                (await _securityPolicyProvider.GetPolicyAsync()).LockoutCooldownSeconds
            );
            var now = _timeProvider.GetUtcNow().UtcDateTime;

            if (cooldownExpiry > now)
            {
                _logger.LogDebug("User {UserId} is locked out", userId);
                return SignInResult.Failed(SignInResultCode.UserLockedError, "User is locked out");
            }

            userEntity.LockedUtc = null;
            userEntity.FailedLoginsSinceLastSuccess = 0;
        }

        var successNow = _timeProvider.GetUtcNow().UtcDateTime;
        userEntity.TotalSuccessfulLogins++;
        userEntity.FailedLoginsSinceLastSuccess = 0;
        userEntity.LastSuccessfulLoginUtc = successNow;
        await _userRepo.UpdateAsync(userEntity);

        var secondFactors = await _secondFactorProvider.GetSecondFactorsAsync(userEntity.Id);
        if (secondFactors.Any)
        {
            _logger.LogDebug(
                "User {UserId} has a second factor, creating MFA challenge for federated sign in",
                userEntity.Id
            );
            return await CreateMfaChallengeAsync(userEntity.Id, deviceId, accountId, secondFactors);
        }

        var result = await FinishSignInAsync(userEntity, accountId, deviceId, "federated sign in");

        if (result.ResultCode == SignInResultCode.Success)
        {
            _logger.LogDebug("User {UserId} signed in through an identity provider", userEntity.Id);
        }

        return result;
    }

    public async Task<StartPasskeyVerificationResult> StartPasskeyMfaAsync(
        StartPasskeyMfaRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var (challenge, failure) = await PendingMfaChallengeAsync(request.MfaChallengeToken);
        if (challenge == null)
        {
            return new(
                StartPasskeyVerificationResultCode.MfaChallengeExpiredError,
                failure!.Message!,
                null
            );
        }

        return await _passkeyProcessor.StartPasskeyVerificationAsync(
            challenge.UserId,
            PasskeyChallengePurpose.SignIn,
            challenge.Id
        );
    }

    public async Task<SignInResult> VerifyMfaAsync(VerifyMfaRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        _logger.LogDebug("Verifying MFA challenge");

        var (challenge, failure) = await PendingMfaChallengeAsync(request.MfaChallengeToken);
        if (challenge == null)
            return failure!;

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var verified = request.PasskeyAssertion is { } assertion
            ? await _secondFactorProvider.VerifyPasskeyAsync(
                challenge.UserId,
                assertion,
                PasskeyChallengePurpose.SignIn,
                challenge.Id
            )
            : await _secondFactorProvider.VerifyCodeAsync(
                challenge.UserId,
                request.Code ?? string.Empty
            );

        if (!verified)
        {
            challenge.FailedAttempts++;
            await _mfaChallengeRepo.UpdateAsync(challenge);

            _logger.LogDebug(
                "MFA verification failed for user {UserId}, attempt {Attempt}",
                challenge.UserId,
                challenge.FailedAttempts
            );

            return SignInResult.Failed(SignInResultCode.InvalidMfaCodeError, "Invalid MFA code");
        }

        challenge.CompletedUtc = now;
        await _mfaChallengeRepo.UpdateAsync(challenge);
        _logger.LogDebug("MFA challenge verified for user {UserId}", challenge.UserId);

        var userEntity = await _userRepo.GetAsync(u => u.Id == challenge.UserId);
        if (userEntity == null)
            return SignInResult.Failed(SignInResultCode.UserNotFoundError, "User not found");

        var result = await FinishSignInAsync(
            userEntity,
            challenge.AccountId,
            challenge.DeviceId,
            "MFA verification"
        );

        if (result.ResultCode == SignInResultCode.Success)
        {
            _logger.LogDebug("User {UserId} signed in after MFA verification", challenge.UserId);
        }

        return result;
    }

    public async Task<SignInResult> CompleteEmailVerificationAsync(
        CompleteEmailVerificationRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var outcome = await _emailVerificationProcessor.CompleteChallengeAsync(
            request.EmailVerificationChallengeToken
        );
        return outcome.ResultCode switch
        {
            EmailVerificationChallengeOutcomeCode.Confirmed =>
                await GenerateAuthTokenAndSetContextAsync(
                    outcome.UserId,
                    outcome.AccountId,
                    outcome.DeviceId,
                    "email verification"
                ),
            EmailVerificationChallengeOutcomeCode.Pending => SignInResult.Failed(
                SignInResultCode.EmailVerificationPendingError,
                "The email has not been confirmed yet"
            ),
            _ => SignInResult.Failed(
                SignInResultCode.EmailVerificationChallengeExpiredError,
                "Sign in again to continue"
            ),
        };
    }

    public async Task<SignInResult> SignInWithApiKeyAsync(SignInWithApiKeyRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var result = await _apiKeyAuthenticationProvider.GetApiKeyAuthTokenAsync(
            new(request.ApiKey, request.DeviceId)
        );
        if (result.ResultCode != ApiKeyAuthTokenResultCode.Success)
            return SignInResult.Failed(SignInResultCode.InvalidApiKeyError, "Invalid API key");

        SetApiKeyContext(result);
        return new SignInResult(
            SignInResultCode.Success,
            null,
            result.Token,
            result.TokenId,
            RefreshToken: result.RefreshToken,
            RefreshExpiresUtc: result.RefreshExpiresUtc
        );
    }

    public async Task<RenewAuthTokenResult> RenewAuthTokenAsync(RenewAuthTokenRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var renewal = await _sessionTokenProvider.BeginRenewalAsync(request.RefreshToken);
        if (renewal.Token?.ApiKeyId != null)
        {
            var keyResult = await _apiKeyAuthenticationProvider.RenewApiKeyAuthTokenAsync(renewal);
            if (keyResult.ResultCode != ApiKeyAuthTokenResultCode.Success)
                return keyResult.ResultCode.ToFailedRenewAuthTokenResult();

            SetApiKeyContext(keyResult);
            return new RenewAuthTokenResult(
                RenewAuthTokenResultCode.Success,
                null,
                keyResult.Token,
                keyResult.TokenId,
                keyResult.RefreshToken,
                keyResult.RefreshExpiresUtc
            );
        }

        var renewResult = await _authenticationProvider.RenewUserAuthTokenAsync(renewal);

        if (
            renewResult.ResultCode != RenewUserAuthTokenResultCode.Success
            || renewResult.User == null
        )
        {
            return renewResult.ResultCode.ToFailedRenewAuthTokenResult();
        }

        _userContextSetter.SetUserContext(
            new UserContext(
                renewResult.User,
                renewResult.CurrentAccount,
                renewResult.DeviceId!,
                renewResult.AvailableAccounts,
                renewResult.TokenId,
                renewResult.EnteredAsPlatformMember
            )
        );

        return new RenewAuthTokenResult(
            RenewAuthTokenResultCode.Success,
            null,
            renewResult.Token,
            renewResult.TokenId,
            renewResult.RefreshToken,
            renewResult.RefreshExpiresUtc
        );
    }

    public async Task<SignInResult> SwitchAccountAsync(SwitchAccountRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var context = _userContextProvider.GetUserContext();
        if (context == null)
        {
            _logger.LogDebug("No user context available for account switch");
            return SignInResult.Failed(
                SignInResultCode.InvalidAuthTokenError,
                "No user context available"
            );
        }

        if (context.IsSystemContext || context.User == null)
        {
            return SignInResult.Failed(
                SignInResultCode.InvalidAuthTokenError,
                "Only a user can switch accounts"
            );
        }

        _logger.LogDebug(
            "User {UserId} switching to account {AccountId}",
            context.User!.Id,
            request.AccountId
        );

        var result = await GenerateAuthTokenAndSetContextAsync(
            context.User.Id,
            request.AccountId,
            context.DeviceId,
            "account switch",
            context.AuthTokenId
        );

        if (result.ResultCode == SignInResultCode.Success)
        {
            var newContext = _userContextProvider.GetUserContext();
            _logger.LogDebug(
                "User {UserId} switched to account {AccountId}",
                context.User!.Id,
                newContext?.CurrentAccount?.Id
            );
        }

        return result;
    }

    public async Task<RetrieveListResult<UserSession>> ListSessionsAsync()
    {
        var context = GetUserSessionContext();
        if (context == null)
        {
            return new RetrieveListResult<UserSession>(
                RetrieveResultCode.UnauthorizedError,
                "A non-system user context is required",
                null
            );
        }

        var sessions = await _authenticationProvider.ListUserSessionsAsync(
            context.User!.Id,
            context.AuthTokenId
        );

        return new RetrieveListResult<UserSession>(
            RetrieveResultCode.Success,
            string.Empty,
            new PagedResult<UserSession>(sessions, sessions.Count, 1, false)
        );
    }

    public async Task<ModifyResult> RevokeSessionAsync(RevokeSessionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var context = GetUserSessionContext();
        if (context == null)
            return new ModifyResult(
                ModifyResultCode.UnauthorizedError,
                "A non-system user context is required"
            );

        var revoked = await _authenticationProvider.RevokeUserAuthTokenByIdAsync(
            context.User!.Id,
            request.SessionId
        );

        if (!revoked)
            return new ModifyResult(ModifyResultCode.NotFoundError, "Session not found");

        if (context.AuthTokenId == request.SessionId)
        {
            _userContextSetter.ClearUserContext(context.User.Id);
            _authorizationCacheClearer.ClearCache();
        }

        return new ModifyResult(ModifyResultCode.Success, string.Empty);
    }

    public async Task<ModifyResult> RevokeOtherSessionsAsync()
    {
        var context = GetUserSessionContext();
        if (context == null || !context.AuthTokenId.HasValue)
            return new ModifyResult(
                ModifyResultCode.UnauthorizedError,
                "A non-system user context is required"
            );

        var revoked = await _authenticationProvider.RevokeOtherUserAuthTokensAsync(
            context.User!.Id,
            context.AuthTokenId.Value
        );

        if (!revoked)
            return new ModifyResult(ModifyResultCode.NotFoundError, "Current session not found");

        return new ModifyResult(ModifyResultCode.Success, string.Empty);
    }

    public async Task<bool> SignOutAsync(SignOutRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var context = _userContextProvider.GetUserContext();
        if (context == null)
        {
            _logger.LogDebug("No user context available for sign out");
            return false;
        }

        if (context.IsSystemContext)
        {
            _logger.LogDebug("System context cannot sign out");
            return false;
        }

        if (context.ApiKey is { } apiKey)
        {
            var revoked =
                Guid.TryParse(request.TokenId, out var keyTokenId)
                && await _apiKeyAuthenticationProvider.RevokeApiKeyAuthTokenByIdAsync(
                    apiKey.Id,
                    keyTokenId
                );
            _userContextSetter.ClearUserContext(apiKey.Id);
            _authorizationCacheClearer.ClearCache();
            return revoked;
        }

        _logger.LogDebug(
            "Signing out user {UserId} with token {TokenId}, account {AccountId}, device {DeviceId}",
            context.User!.Id,
            request.TokenId,
            context.CurrentAccount?.Id,
            context.DeviceId
        );

        var revokeRequest = new RevokeUserAuthTokenRequest(
            context.User.Id,
            request.TokenId,
            context.DeviceId,
            context.CurrentAccount?.Id
        );
        var result = await _authenticationProvider.RevokeUserAuthTokenAsync(revokeRequest);
        _userContextSetter.ClearUserContext(context.User.Id);
        _authorizationCacheClearer.ClearCache();

        _logger.LogDebug(
            "User {UserId} signed out with token {TokenId}: {Result}",
            context.User.Id,
            request.TokenId,
            result
        );

        return result;
    }

    public async Task SignOutAllAsync()
    {
        var context = _userContextProvider.GetUserContext();
        if (context == null)
        {
            _logger.LogDebug("No user context available for sign out");
            return;
        }

        if (context.IsSystemContext)
        {
            _logger.LogDebug("System context cannot sign out");
            return;
        }

        if (context.ApiKey is { } apiKey)
        {
            await _apiKeyAuthenticationProvider.RevokeAllApiKeyAuthTokensAsync(apiKey.Id);
            _userContextSetter.ClearUserContext(apiKey.Id);
            _authorizationCacheClearer.ClearCache();
            return;
        }

        var userId = context.User!.Id;
        _logger.LogDebug("Signing out all sessions for user {UserId}", userId);

        await _authenticationProvider.RevokeAllUserAuthTokensAsync(userId);
        _userContextSetter.ClearUserContext(userId);
        _authorizationCacheClearer.ClearCache();

        _logger.LogDebug("All sessions signed out for user {UserId}", userId);
    }

    public async Task<DeleteExpiredAuthTokensResult> DeleteExpiredAuthTokensAsync()
    {
        if (_userContextProvider.GetUserContext()?.IsSystemContext != true)
            return new DeleteExpiredAuthTokensResult(
                DeleteExpiredAuthTokensResultCode.UnauthorizedError,
                "Deleting expired auth tokens requires system context",
                0
            );

        var deletedCount = await _sessionTokenProvider.DeleteExpiredAsync();
        return new DeleteExpiredAuthTokensResult(
            DeleteExpiredAuthTokensResultCode.Success,
            string.Empty,
            deletedCount
        );
    }

    private async Task<(
        MfaChallengeEntity? Challenge,
        SignInResult? Failure
    )> PendingMfaChallengeAsync(string challengeToken)
    {
        var challenge = await _mfaChallengeRepo.GetAsync(c => c.ChallengeToken == challengeToken);
        var reason = challenge.RefusalReasonAt(_timeProvider.GetUtcNow().UtcDateTime);
        if (reason == null)
            return (challenge, null);

        _logger.LogDebug("MFA challenge refused: {Reason}", reason);
        return (null, SignInResult.Failed(SignInResultCode.MfaChallengeExpiredError, reason));
    }

    private async Task<SignInResult> CreateMfaChallengeAsync(
        Guid userId,
        string deviceId,
        Guid? accountId,
        SecondFactors secondFactors
    )
    {
        var tokenBytes = RandomNumberGenerator.GetBytes(MfaChallengeEntity.CHALLENGE_TOKEN_BYTES);
        var challengeToken = Convert.ToBase64String(tokenBytes);
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var entity = new MfaChallengeEntity
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            ChallengeToken = challengeToken,
            DeviceId = deviceId,
            AccountId = accountId,
            ExpiresUtc = now.AddSeconds(
                (await _securityPolicyProvider.GetPolicyAsync()).MfaChallengeTimeoutSeconds
            ),
        };
        await _mfaChallengeRepo.CreateAsync(entity);

        return new SignInResult(
            SignInResultCode.MfaRequiredChallenge,
            "MFA verification required",
            null,
            null,
            challengeToken,
            SecondFactors: secondFactors
        );
    }

    private async Task<SignInResult> FinishSignInAsync(
        UserEntity userEntity,
        Guid? accountId,
        string deviceId,
        string operationName
    )
    {
        if (
            userEntity.EmailVerifiedUtc == null
            && await _emailVerificationRequirement.AppliesAsync()
        )
        {
            _logger.LogDebug(
                "User {UserId} has not confirmed their email, creating an email verification challenge",
                userEntity.Id
            );
            var challengeToken = await _emailVerificationProcessor.CreateChallengeAsync(
                userEntity.Id,
                deviceId,
                accountId
            );
            return new SignInResult(
                SignInResultCode.EmailVerificationRequiredChallenge,
                "Email verification required",
                null,
                null,
                EmailVerificationChallengeToken: challengeToken
            );
        }

        return await GenerateAuthTokenAndSetContextAsync(
            userEntity.Id,
            accountId,
            deviceId,
            operationName
        );
    }

    private async Task<SignInResult> GenerateAuthTokenAndSetContextAsync(
        Guid userId,
        Guid? accountId,
        string deviceId,
        string operationName,
        Guid? continuedTokenId = null
    )
    {
        var authTokenResult = await _authenticationProvider.GetUserAuthTokenAsync(
            new GetUserAuthTokenRequest(userId, deviceId, accountId, continuedTokenId)
        );

        if (authTokenResult.ResultCode != UserAuthTokenResultCode.Success)
        {
            _logger.LogWarning(
                "Failed to create auth token for {OperationName}: {ResultCode}",
                operationName,
                authTokenResult.ResultCode
            );

            return authTokenResult.ResultCode.ToFailedSignInResult(accountId);
        }

        var userContext = new UserContext(
            authTokenResult.User!,
            authTokenResult.CurrentAccount,
            deviceId,
            authTokenResult.AvailableAccounts,
            authTokenResult.TokenId,
            authTokenResult.EnteredAsPlatformMember
        );

        _userContextSetter.SetUserContext(userContext);

        return new SignInResult(
            SignInResultCode.Success,
            null,
            authTokenResult.Token,
            authTokenResult.TokenId,
            RefreshToken: authTokenResult.RefreshToken,
            RefreshExpiresUtc: authTokenResult.RefreshExpiresUtc
        );
    }

    public async Task<UserAuthTokenValidationResultCode> AuthenticateWithTokenAsync(
        string authToken
    )
    {
        ArgumentNullException.ThrowIfNull(authToken, nameof(authToken));

        if (
            _sessionTokenProvider.ReadClaims(authToken, out _)?.PrincipalType
            == TokenPrincipalType.ApiKey
        )
        {
            var keyResult = await _apiKeyAuthenticationProvider.ValidateApiKeyAuthTokenAsync(
                authToken
            );
            if (keyResult.ResultCode != ApiKeyAuthTokenResultCode.Success)
                return UserAuthTokenValidationResultCode.TokenValidationFailed;

            SetApiKeyContext(keyResult);
            return UserAuthTokenValidationResultCode.Success;
        }

        var validationResult = await _authenticationProvider.ValidateUserAuthTokenAsync(authToken);

        if (
            validationResult.ResultCode != UserAuthTokenValidationResultCode.Success
            || validationResult.User == null
        )
        {
            return validationResult.ResultCode;
        }

        if (string.IsNullOrWhiteSpace(validationResult.DeviceId))
        {
            return UserAuthTokenValidationResultCode.MissingDeviceIdClaim;
        }

        _userContextSetter.SetUserContext(
            new UserContext(
                validationResult.User,
                validationResult.CurrentAccount,
                validationResult.DeviceId,
                validationResult.AvailableAccounts,
                validationResult.TokenId,
                validationResult.EnteredAsPlatformMember
            )
        );
        return UserAuthTokenValidationResultCode.Success;
    }

    public void AuthenticateAsSystem(string deviceId)
    {
        _userContextSetter.SetSystemContext(deviceId);
    }

    private void SetApiKeyContext(ApiKeyAuthTokenResult result) =>
        _userContextSetter.SetUserContext(
            new UserContext(result.ApiKey!, result.Account!, result.DeviceId!, result.TokenId)
        );

    private UserContext? GetUserSessionContext()
    {
        var context = _userContextProvider.GetUserContext();
        if (context == null || context.IsSystemContext || context.User == null)
            return null;

        return context;
    }
}
