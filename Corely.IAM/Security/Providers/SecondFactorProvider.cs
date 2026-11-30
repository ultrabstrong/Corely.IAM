using Corely.Common.Extensions;
using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Passkeys.Processors;
using Corely.IAM.RecoveryCodes.Processors;
using Corely.IAM.TotpAuths.Processors;
using Corely.IAM.Users.Entities;
using Corely.IAM.Users.Enums;

namespace Corely.IAM.Security.Providers;

internal class SecondFactorProvider(
    ITotpAuthProcessor totpAuthProcessor,
    IPasskeyProcessor passkeyProcessor,
    IRecoveryCodeProcessor recoveryCodeProcessor,
    IRepo<UserEntity> userRepo
) : ISecondFactorProvider
{
    private readonly ITotpAuthProcessor _totpAuthProcessor = totpAuthProcessor.ThrowIfNull(
        nameof(totpAuthProcessor)
    );
    private readonly IPasskeyProcessor _passkeyProcessor = passkeyProcessor.ThrowIfNull(
        nameof(passkeyProcessor)
    );
    private readonly IRecoveryCodeProcessor _recoveryCodeProcessor =
        recoveryCodeProcessor.ThrowIfNull(nameof(recoveryCodeProcessor));
    private readonly IRepo<UserEntity> _userRepo = userRepo.ThrowIfNull(nameof(userRepo));

    public async Task<SecondFactors> GetSecondFactorsAsync(Guid userId)
    {
        var totp = await _totpAuthProcessor.IsTotpEnabledAsync(userId);
        var passkey = await _passkeyProcessor.CountPasskeysAsync(userId) > 0;
        if (!totp && !passkey)
            return SecondFactors.None;

        var user = await _userRepo.GetAsync(u => u.Id == userId);
        return new(totp, passkey, user?.PreferredSecondFactor);
    }

    public async Task<bool> VerifyCodeAsync(Guid userId, string code) =>
        !string.IsNullOrWhiteSpace(code)
        && (
            await _totpAuthProcessor.VerifyTotpCodeAsync(userId, code.Trim())
            || await _recoveryCodeProcessor.VerifyRecoveryCodeAsync(userId, code)
        );

    public Task<bool> VerifyPasskeyAsync(
        Guid userId,
        PasskeyAssertion assertion,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId = null
    ) => _passkeyProcessor.VerifyPasskeyAsync(userId, assertion, purpose, mfaChallengeId);

    public async Task SetPreferredSecondFactorAsync(Guid userId, SecondFactor? preferred)
    {
        var user = await _userRepo.GetAsync(u => u.Id == userId);
        if (user == null || user.PreferredSecondFactor == preferred)
            return;

        user.PreferredSecondFactor = preferred;
        await _userRepo.UpdateAsync(user);
    }

    public async Task<string[]?> IssueRecoveryCodesIfFirstAsync(
        Guid userId,
        SecondFactors before
    ) => before.Any ? null : await _recoveryCodeProcessor.IssueRecoveryCodesAsync(userId);

    public async Task SettleAfterRemovalAsync(Guid userId)
    {
        var factors = await GetSecondFactorsAsync(userId);
        if (!factors.Any)
            await _recoveryCodeProcessor.DeleteRecoveryCodesAsync(userId);
        if (!factors.HasBoth)
            await SetPreferredSecondFactorAsync(userId, null);
    }
}
