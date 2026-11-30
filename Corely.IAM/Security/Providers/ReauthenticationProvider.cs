using Corely.Common.Extensions;
using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.BasicAuths.Entities;
using Corely.IAM.BasicAuths.Models;
using Corely.IAM.BasicAuths.Processors;
using Corely.IAM.FederatedIdentities.Processors;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Platform.Providers;
using Corely.IAM.Security.Entities;
using Corely.IAM.Security.Models;
using Corely.IAM.Users.Entities;
using Corely.IAM.Users.Providers;

namespace Corely.IAM.Security.Providers;

internal class ReauthenticationProvider(
    IRepo<UserEntity> userRepo,
    IBasicAuthProcessor basicAuthProcessor,
    ISecondFactorProvider secondFactorProvider,
    ISecurityPolicyProvider securityPolicyProvider,
    TimeProvider timeProvider,
    IReadonlyRepo<BasicAuthEntity> basicAuthRepo,
    IReadonlyRepo<AuthTokenEntity> authTokenRepo,
    IFederatedIdentityProcessor federatedIdentityProcessor,
    IUserContextProvider userContextProvider
) : IReauthenticationProvider
{
    private readonly IRepo<UserEntity> _userRepo = userRepo.ThrowIfNull(nameof(userRepo));
    private readonly IBasicAuthProcessor _basicAuthProcessor = basicAuthProcessor.ThrowIfNull(
        nameof(basicAuthProcessor)
    );
    private readonly ISecondFactorProvider _secondFactorProvider = secondFactorProvider.ThrowIfNull(
        nameof(secondFactorProvider)
    );
    private readonly ISecurityPolicyProvider _securityPolicyProvider =
        securityPolicyProvider.ThrowIfNull(nameof(securityPolicyProvider));
    private readonly TimeProvider _timeProvider = timeProvider.ThrowIfNull(nameof(timeProvider));
    private readonly IReadonlyRepo<BasicAuthEntity> _basicAuthRepo = basicAuthRepo.ThrowIfNull(
        nameof(basicAuthRepo)
    );
    private readonly IReadonlyRepo<AuthTokenEntity> _authTokenRepo = authTokenRepo.ThrowIfNull(
        nameof(authTokenRepo)
    );
    private readonly IFederatedIdentityProcessor _federatedIdentityProcessor =
        federatedIdentityProcessor.ThrowIfNull(nameof(federatedIdentityProcessor));
    private readonly IUserContextProvider _userContextProvider = userContextProvider.ThrowIfNull(
        nameof(userContextProvider)
    );

    public async Task<ReauthenticationResult> VerifyAccountKeyProofAsync(
        Guid userId,
        AccountKeyProof proof
    )
    {
        var identity = await VerifyIdentityAsync(userId, proof.CurrentPassword);
        return identity.ResultCode == ReauthenticationResultCode.Success
            ? await VerifySecondFactorAsync(userId, proof.SecondFactor)
            : identity;
    }

    public async Task<ReauthenticationResult> VerifyIdentityAsync(
        Guid userId,
        string? currentPassword
    )
    {
        if (await _basicAuthRepo.AnyAsync(b => b.UserId == userId))
        {
            return await VerifyCurrentPasswordAsync(userId, currentPassword);
        }

        if (!await _federatedIdentityProcessor.HasAnyAsync(userId))
        {
            return new(
                ReauthenticationResultCode.NoReauthenticationMethodError,
                "This needs proof that it is you, and you have no way to give it yet. Set a password on your profile, then try again."
            );
        }

        var userEntity = await _userRepo.GetAsync(u => u.Id == userId);
        var policy = await _securityPolicyProvider.GetPolicyAsync();
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        if (userEntity?.LockedUtc?.AddSeconds(policy.LockoutCooldownSeconds) > now)
        {
            return new(ReauthenticationResultCode.UserLockedError, "User is locked out");
        }

        var tokenId = _userContextProvider.GetUserContext()?.AuthTokenId;
        var sessionId = tokenId is null
            ? null
            : (await _authTokenRepo.GetAsync(t => t.Id == tokenId))?.SessionId;
        return
            sessionId is { } id
            && await _federatedIdentityProcessor.ConsumeReauthenticationAsync(userId, id)
            ? ReauthenticationResult.Succeeded
            : new(
                ReauthenticationResultCode.FederatedSignInRequiredError,
                "Sign in again with an account linked to you to continue"
            );
    }

    public async Task<ReauthenticationResult> VerifyCurrentPasswordAsync(
        Guid userId,
        string? currentPassword
    )
    {
        if (string.IsNullOrWhiteSpace(currentPassword))
        {
            return new(
                ReauthenticationResultCode.InvalidCurrentPasswordError,
                "Current password is required"
            );
        }

        var userEntity = await _userRepo.GetAsync(u => u.Id == userId);
        if (userEntity == null)
        {
            return new(
                ReauthenticationResultCode.InvalidCurrentPasswordError,
                "Current password is incorrect"
            );
        }

        var policy = await _securityPolicyProvider.GetPolicyAsync();
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        if (userEntity.LockedUtc != null)
        {
            if (userEntity.LockedUtc.Value.AddSeconds(policy.LockoutCooldownSeconds) > now)
            {
                return new(ReauthenticationResultCode.UserLockedError, "User is locked out");
            }

            userEntity.LockedUtc = null;
            userEntity.FailedLoginsSinceLastSuccess = 0;
        }

        var verifyResult = await _basicAuthProcessor.VerifyBasicAuthAsync(
            new(userId, currentPassword)
        );
        if (verifyResult.ResultCode == VerifyBasicAuthResultCode.UserNotFoundError)
        {
            return new(
                ReauthenticationResultCode.BasicAuthNotFoundError,
                "No password set for this user"
            );
        }

        if (verifyResult.ResultCode == VerifyBasicAuthResultCode.Success && verifyResult.IsValid)
        {
            return ReauthenticationResult.Succeeded;
        }

        userEntity.FailedLoginsSinceLastSuccess++;
        userEntity.TotalFailedLogins++;
        userEntity.LastFailedLoginUtc = now;
        if (userEntity.FailedLoginsSinceLastSuccess >= policy.MaxLoginAttempts)
        {
            userEntity.LockedUtc = now;
        }
        await _userRepo.UpdateAsync(userEntity);

        return new(
            ReauthenticationResultCode.InvalidCurrentPasswordError,
            "Current password is incorrect"
        );
    }

    public async Task<ReauthenticationResult> VerifySecondFactorAsync(
        Guid userId,
        SecondFactorProof proof
    )
    {
        if (!(await _secondFactorProvider.GetSecondFactorsAsync(userId)).Any)
        {
            return ReauthenticationResult.Succeeded;
        }

        if (proof.IsEmpty)
        {
            return new(
                ReauthenticationResultCode.SecondFactorRequiredError,
                "A second factor is required"
            );
        }

        var verified = proof.PasskeyAssertion is { } assertion
            ? await _secondFactorProvider.VerifyPasskeyAsync(
                userId,
                assertion,
                PasskeyChallengePurpose.Reauthenticate
            )
            : await _secondFactorProvider.VerifyCodeAsync(userId, proof.Code!);
        return verified
            ? ReauthenticationResult.Succeeded
            : new(ReauthenticationResultCode.InvalidSecondFactorError, "Invalid second factor");
    }
}
