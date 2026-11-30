using Corely.Common.Extensions;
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

    private readonly IRepo<PasskeyEntity> _passkeyRepo = passkeyRepo.ThrowIfNull(
        nameof(passkeyRepo)
    );
    private readonly IRepo<PasskeyChallengeEntity> _challengeRepo = challengeRepo.ThrowIfNull(
        nameof(challengeRepo)
    );
    private readonly IRepo<UserEntity> _userRepo = userRepo.ThrowIfNull(nameof(userRepo));
    private readonly IReadonlyRepo<TotpAuthEntity> _totpAuthRepo = totpAuthRepo.ThrowIfNull(
        nameof(totpAuthRepo)
    );
    private readonly IWebAuthnProvider _webAuthnProvider = webAuthnProvider.ThrowIfNull(
        nameof(webAuthnProvider)
    );
    private readonly ISecurityPolicyProvider _securityPolicyProvider =
        securityPolicyProvider.ThrowIfNull(nameof(securityPolicyProvider));
    private readonly IValidationProvider _validationProvider = validationProvider.ThrowIfNull(
        nameof(validationProvider)
    );
    private readonly TimeProvider _timeProvider = timeProvider.ThrowIfNull(nameof(timeProvider));
    private readonly ILogger<PasskeyProcessor> _logger = logger.ThrowIfNull(nameof(logger));

    public async Task<StartPasskeyRegistrationResult> StartPasskeyRegistrationAsync(Guid userId)
    {
        var policy = await _securityPolicyProvider.GetPolicyAsync();
        if (policy.PasskeyRelyingParty is not { } relyingParty)
        {
            return new(
                StartPasskeyRegistrationResultCode.PasskeysNotConfiguredError,
                NOT_CONFIGURED,
                null
            );
        }

        var user = await _userRepo.GetAsync(u => u.Id == userId);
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
            user.WebAuthnUserHandle = _webAuthnProvider.CreateUserHandle();
            await _userRepo.UpdateAsync(user);
        }

        var challenge = await CreateChallengeAsync(
            userId,
            PasskeyChallengePurpose.Register,
            null,
            policy.MfaChallengeTimeoutSeconds
        );
        var existing = await _passkeyRepo.ListAsync(p => p.UserId == userId);

        return new(
            StartPasskeyRegistrationResultCode.Success,
            string.Empty,
            _webAuthnProvider.CreationOptionsJson(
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
        var validation = _validationProvider.ValidateAndLog(request);
        if (!validation.IsValid)
            return Failed(RegisterPasskeyResultCode.ValidationError, validation.Message);

        var policy = await _securityPolicyProvider.GetPolicyAsync();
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

        var check = _webAuthnProvider.CheckAttestation(
            request.Attestation,
            challenge.Challenge,
            relyingParty
        );
        if (!check.IsValid)
        {
            _logger.LogDebug(
                "Passkey attestation for UserId {UserId} refused: {ResultCode}",
                userId,
                check.ResultCode
            );
            return Failed(
                RegisterPasskeyResultCode.InvalidAttestationError,
                "The passkey could not be verified"
            );
        }

        if (await _passkeyRepo.AnyAsync(p => p.CredentialId == request.Attestation.CredentialId))
        {
            return Failed(
                RegisterPasskeyResultCode.CredentialExistsError,
                "This passkey is already registered"
            );
        }

        var name = string.IsNullOrWhiteSpace(request.Name)
            ? Passkey.DefaultName(
                await _passkeyRepo.QueryAsync(q =>
                    q.Where(p => p.UserId == userId).Select(p => p.Name)
                )
            )
            : request.Name.Trim();
        var entity = request.Attestation.ToEntity(userId, name, check);
        await _passkeyRepo.CreateAsync(entity);

        _logger.LogDebug("Passkey {PasskeyId} registered for UserId {UserId}", entity.Id, userId);
        return new(RegisterPasskeyResultCode.Success, string.Empty, entity.Id, null);
    }

    public async Task<RetrieveSingleResult<List<Passkey>>> ListPasskeysAsync(Guid userId)
    {
        var passkeys = await _passkeyRepo.ListAsync(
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
        var validation = _validationProvider.ValidateAndLog(request);
        if (!validation.IsValid)
            return new(ModifyResultCode.ValidationError, validation.Message);

        var passkey = await _passkeyRepo.GetAsync(p =>
            p.Id == request.PasskeyId && p.UserId == userId
        );
        if (passkey == null)
            return new(ModifyResultCode.NotFoundError, "Passkey not found");

        passkey.Name = request.Name.Trim();
        await _passkeyRepo.UpdateAsync(passkey);
        return new(ModifyResultCode.Success, string.Empty);
    }

    public async Task<DeregisterPasskeyResult> DeregisterPasskeyAsync(Guid userId, Guid passkeyId)
    {
        var passkey = await _passkeyRepo.GetAsync(p => p.Id == passkeyId && p.UserId == userId);
        if (passkey == null)
            return new(DeregisterPasskeyResultCode.NotFoundError, "Passkey not found");

        await _passkeyRepo.DeleteAsync(passkey);

        _logger.LogDebug("Passkey {PasskeyId} removed for UserId {UserId}", passkeyId, userId);
        return new(DeregisterPasskeyResultCode.Success, string.Empty);
    }

    public async Task<StartPasskeyVerificationResult> StartPasskeyVerificationAsync(
        Guid userId,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId
    )
    {
        var policy = await _securityPolicyProvider.GetPolicyAsync();
        if (policy.PasskeyRelyingParty is not { } relyingParty)
        {
            return new(
                StartPasskeyVerificationResultCode.PasskeysNotConfiguredError,
                NOT_CONFIGURED,
                null
            );
        }

        var passkeys = await _passkeyRepo.ListAsync(p => p.UserId == userId);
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
            _webAuthnProvider.RequestOptionsJson(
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
        var policy = await _securityPolicyProvider.GetPolicyAsync();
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

        var passkey = await _passkeyRepo.GetAsync(p =>
            p.CredentialId == assertion.CredentialId && p.UserId == userId
        );
        if (passkey == null)
            return false;

        if (assertion.UserHandle != null)
        {
            var user = await _userRepo.GetAsync(u => u.Id == userId);
            if (user?.WebAuthnUserHandle != assertion.UserHandle)
                return false;
        }

        var check = _webAuthnProvider.CheckAssertion(
            assertion,
            challenge.Challenge,
            relyingParty,
            passkey
        );
        if (!check.IsValid)
        {
            _logger.LogDebug(
                "Passkey assertion for UserId {UserId} refused: {ResultCode}",
                userId,
                check.ResultCode
            );
            return false;
        }

        passkey.SignCount = check.SignCount;
        passkey.IsUserVerified = check.UserVerified;
        passkey.LastUsedUtc = _timeProvider.GetUtcNow().UtcDateTime;
        await _passkeyRepo.UpdateAsync(passkey);
        return true;
    }

    public Task<int> CountPasskeysAsync(Guid userId) =>
        _passkeyRepo.CountAsync(p => p.UserId == userId);

    public async Task<int> CountPasskeyOnlyUsersAsync()
    {
        var userIds = await _passkeyRepo.QueryAsync(q => q.Select(p => p.UserId).Distinct());
        if (userIds.Count == 0)
            return 0;

        var withTotp = await _totpAuthRepo.QueryAsync(q =>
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
        var challenge = _webAuthnProvider.CreateChallenge();
        await _challengeRepo.CreateAsync(
            new PasskeyChallengeEntity
            {
                Id = Guid.CreateVersion7(),
                UserId = userId,
                Purpose = purpose,
                Challenge = challenge,
                MfaChallengeId = mfaChallengeId,
                ExpiresUtc = _timeProvider.GetUtcNow().UtcDateTime.AddSeconds(timeoutSeconds),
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

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var challenge = await _challengeRepo.GetAsync(c =>
            c.Challenge == clientData.Challenge
            && c.UserId == userId
            && c.Purpose == purpose
            && c.MfaChallengeId == mfaChallengeId
            && c.UsedUtc == null
        );
        if (challenge == null)
            return null;

        challenge.UsedUtc = now;
        await _challengeRepo.UpdateAsync(challenge);
        return challenge.ExpiresUtc > now ? challenge : null;
    }

    private static RegisterPasskeyResult Failed(
        RegisterPasskeyResultCode resultCode,
        string message
    ) => new(resultCode, message, Guid.Empty, null);
}
