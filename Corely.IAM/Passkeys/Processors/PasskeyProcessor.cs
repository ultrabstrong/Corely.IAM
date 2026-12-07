using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Entities;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Mappers;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Passkeys.Providers;
using Corely.IAM.Platform.Providers;
using Corely.IAM.TotpAuths.Entities;
using Corely.IAM.Users.Entities;
using Corely.IAM.Validators;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Passkeys.Processors;

internal class PasskeyProcessor(
    IRepo<PasskeyEntity> passkeyRepo,
    IRepo<PasskeyChallengeEntity> challengeRepo,
    IRepo<UserEntity> userRepo,
    IReadonlyRepo<TotpAuthEntity> totpAuthRepo,
    IWebAuthnProvider webAuthnProvider,
    ISecurityPolicyProvider securityPolicyProvider,
    IValidationProvider validationProvider,
    TimeProvider timeProvider,
    ILogger<PasskeyProcessor> logger
) : IPasskeyProcessor
{
    private const string NOT_CONFIGURED = "Passkeys are not set up on this host";

    public async Task<StartPasskeyRegistrationResult> StartPasskeyRegistrationAsync(Guid userId)
    {
        var policy = await securityPolicyProvider.GetPolicyAsync();
        if (policy.PasskeyRelyingParty is not { } relyingParty)
        {
            return new(
                StartPasskeyRegistrationResultCode.PasskeysNotConfiguredError,
                NOT_CONFIGURED,
                null
            );
        }

        var user = await userRepo.GetAsync(u => u.Id == userId);
        if (user == null)
        {
            return new(
                StartPasskeyRegistrationResultCode.UserNotFoundError,
                "User not found",
                null
            );
        }

        if (user.WebAuthnUserHandle == null)
        {
            user.WebAuthnUserHandle = webAuthnProvider.CreateUserHandle();
            await userRepo.UpdateAsync(user);
        }

        var challenge = await CreateChallengeAsync(
            userId,
            PasskeyChallengePurpose.Register,
            null,
            policy.MfaChallengeTimeoutSeconds
        );
        var existing = await passkeyRepo.ListAsync(p => p.UserId == userId);

        return new(
            StartPasskeyRegistrationResultCode.Success,
            string.Empty,
            webAuthnProvider.CreationOptionsJson(
                relyingParty,
                user.WebAuthnUserHandle,
                user.Username,
                user.Email,
                challenge,
                policy.MfaChallengeTimeoutSeconds,
                existing
            )
        );
    }

    public async Task<RegisterPasskeyResult> RegisterPasskeyAsync(
        Guid userId,
        RegisterPasskeyRequest request
    )
    {
        var validation = validationProvider.ValidateAndLog(request);
        if (!validation.IsValid)
            return Failed(RegisterPasskeyResultCode.ValidationError, validation.Message);

        var policy = await securityPolicyProvider.GetPolicyAsync();
        if (policy.PasskeyRelyingParty is not { } relyingParty)
            return Failed(RegisterPasskeyResultCode.PasskeysNotConfiguredError, NOT_CONFIGURED);

        var challenge = await ConsumeChallengeAsync(
            userId,
            request.Attestation.ClientDataJson,
            PasskeyChallengePurpose.Register,
            null
        );
        if (challenge == null)
        {
            return Failed(
                RegisterPasskeyResultCode.ChallengeNotFoundError,
                "The passkey request expired or was already used. Try again."
            );
        }

        var check = webAuthnProvider.CheckAttestation(
            request.Attestation,
            challenge.Challenge,
            relyingParty
        );
        if (!check.IsValid)
        {
            logger.LogDebug(
                "Passkey attestation for UserId {UserId} refused: {ResultCode}",
                userId,
                check.ResultCode
            );
            return Failed(
                RegisterPasskeyResultCode.InvalidAttestationError,
                "The passkey could not be verified"
            );
        }

        if (await passkeyRepo.AnyAsync(p => p.CredentialId == request.Attestation.CredentialId))
        {
            return Failed(
                RegisterPasskeyResultCode.CredentialExistsError,
                "This passkey is already registered"
            );
        }

        var name = string.IsNullOrWhiteSpace(request.Name)
            ? Passkey.DefaultName(
                await passkeyRepo.QueryAsync(q =>
                    q.Where(p => p.UserId == userId).Select(p => p.Name)
                )
            )
            : request.Name.Trim();
        var entity = request.Attestation.ToEntity(userId, name, check);
        await passkeyRepo.CreateAsync(entity);

        logger.LogDebug("Passkey {PasskeyId} registered for UserId {UserId}", entity.Id, userId);
        return new(RegisterPasskeyResultCode.Success, string.Empty, entity.Id, null);
    }

    public async Task<RetrieveSingleResult<List<Passkey>>> ListPasskeysAsync(Guid userId)
    {
        var passkeys = await passkeyRepo.ListAsync(
            p => p.UserId == userId,
            orderBy: q => q.OrderBy(p => p.CreatedUtc)
        );
        return new(
            RetrieveResultCode.Success,
            string.Empty,
            [.. passkeys.Select(p => p.ToModel())],
            null
        );
    }

    public async Task<ModifyResult> ModifyPasskeyAsync(Guid userId, UpdatePasskeyRequest request)
    {
        var validation = validationProvider.ValidateAndLog(request);
        if (!validation.IsValid)
            return new(ModifyResultCode.ValidationError, validation.Message);

        var passkey = await passkeyRepo.GetAsync(p =>
            p.Id == request.PasskeyId && p.UserId == userId
        );
        if (passkey == null)
            return new(ModifyResultCode.NotFoundError, "Passkey not found");

        passkey.Name = request.Name.Trim();
        await passkeyRepo.UpdateAsync(passkey);
        return new(ModifyResultCode.Success, string.Empty);
    }

    public async Task<DeregisterPasskeyResult> DeregisterPasskeyAsync(Guid userId, Guid passkeyId)
    {
        var passkey = await passkeyRepo.GetAsync(p => p.Id == passkeyId && p.UserId == userId);
        if (passkey == null)
            return new(DeregisterPasskeyResultCode.NotFoundError, "Passkey not found");

        await passkeyRepo.DeleteAsync(passkey);

        logger.LogDebug("Passkey {PasskeyId} removed for UserId {UserId}", passkeyId, userId);
        return new(DeregisterPasskeyResultCode.Success, string.Empty);
    }

    public async Task<StartPasskeyVerificationResult> StartPasskeyVerificationAsync(
        Guid userId,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId
    )
    {
        var policy = await securityPolicyProvider.GetPolicyAsync();
        if (policy.PasskeyRelyingParty is not { } relyingParty)
        {
            return new(
                StartPasskeyVerificationResultCode.PasskeysNotConfiguredError,
                NOT_CONFIGURED,
                null
            );
        }

        var passkeys = await passkeyRepo.ListAsync(p => p.UserId == userId);
        if (passkeys.Count == 0)
        {
            return new(
                StartPasskeyVerificationResultCode.NoPasskeysError,
                "No passkey is registered",
                null
            );
        }

        var challenge = await CreateChallengeAsync(
            userId,
            purpose,
            mfaChallengeId,
            policy.MfaChallengeTimeoutSeconds
        );

        return new(
            StartPasskeyVerificationResultCode.Success,
            string.Empty,
            webAuthnProvider.RequestOptionsJson(
                relyingParty,
                challenge,
                policy.MfaChallengeTimeoutSeconds,
                passkeys
            )
        );
    }

    public async Task<bool> VerifyPasskeyAsync(
        Guid userId,
        PasskeyAssertion assertion,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId
    )
    {
        var policy = await securityPolicyProvider.GetPolicyAsync();
        if (policy.PasskeyRelyingParty is not { } relyingParty)
            return false;

        var challenge = await ConsumeChallengeAsync(
            userId,
            assertion.ClientDataJson,
            purpose,
            mfaChallengeId
        );
        if (challenge == null)
            return false;

        var passkey = await passkeyRepo.GetAsync(p =>
            p.CredentialId == assertion.CredentialId && p.UserId == userId
        );
        if (passkey == null)
            return false;

        if (assertion.UserHandle != null)
        {
            var user = await userRepo.GetAsync(u => u.Id == userId);
            if (user?.WebAuthnUserHandle != assertion.UserHandle)
                return false;
        }

        var check = webAuthnProvider.CheckAssertion(
            assertion,
            challenge.Challenge,
            relyingParty,
            passkey
        );
        if (!check.IsValid)
        {
            logger.LogDebug(
                "Passkey assertion for UserId {UserId} refused: {ResultCode}",
                userId,
                check.ResultCode
            );
            return false;
        }

        var readSignCount = passkey.SignCount;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var recorded = await passkeyRepo.ExecuteUpdateAsync(
            p => p.Id == passkey.Id && p.SignCount == readSignCount,
            u =>
                u.SetProperty(p => p.SignCount, (long)check.SignCount)
                    .SetProperty(p => p.IsUserVerified, check.UserVerified)
                    .SetProperty(p => p.LastUsedUtc, now)
        );
        if (recorded == 0)
        {
            logger.LogDebug(
                "Passkey {PasskeyId} was used by another request while this one was checked",
                passkey.Id
            );
            return false;
        }

        return true;
    }

    public Task<int> CountPasskeysAsync(Guid userId) =>
        passkeyRepo.CountAsync(p => p.UserId == userId);

    public async Task<int> CountPasskeyOnlyUsersAsync()
    {
        var userIds = await passkeyRepo.QueryAsync(q => q.Select(p => p.UserId).Distinct());
        if (userIds.Count == 0)
            return 0;

        var withTotp = await totpAuthRepo.QueryAsync(q =>
            q.Where(t => t.IsEnabled && userIds.Contains(t.UserId)).Select(t => t.UserId)
        );
        return userIds.Except(withTotp).Count();
    }

    private async Task<string> CreateChallengeAsync(
        Guid userId,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId,
        int timeoutSeconds
    )
    {
        var challenge = webAuthnProvider.CreateChallenge();
        await challengeRepo.CreateAsync(
            new PasskeyChallengeEntity
            {
                Id = Guid.CreateVersion7(),
                UserId = userId,
                Purpose = purpose,
                Challenge = challenge,
                MfaChallengeId = mfaChallengeId,
                ExpiresUtc = timeProvider.GetUtcNow().UtcDateTime.AddSeconds(timeoutSeconds),
            }
        );
        return challenge;
    }

    private async Task<PasskeyChallengeEntity?> ConsumeChallengeAsync(
        Guid userId,
        string clientDataJson,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId
    )
    {
        if (ClientData.Parse(clientDataJson) is not { } clientData)
            return null;

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var challenge = await challengeRepo.GetAsync(c =>
            c.Challenge == clientData.Challenge
            && c.UserId == userId
            && c.Purpose == purpose
            && c.MfaChallengeId == mfaChallengeId
            && c.UsedUtc == null
        );
        if (challenge == null)
            return null;

        var claimed = await challengeRepo.ExecuteUpdateAsync(
            c => c.Id == challenge.Id && c.UsedUtc == null,
            u => u.SetProperty(c => c.UsedUtc, now)
        );
        return claimed > 0 && challenge.ExpiresUtc > now ? challenge : null;
    }

    private static RegisterPasskeyResult Failed(
        RegisterPasskeyResultCode resultCode,
        string message
    ) => new(resultCode, message, Guid.Empty, null);
}
