using System.Security.Cryptography;
using Corely.Common.Extensions;
using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Extensions;
using Corely.IAM.Platform.Providers;
using Corely.IAM.RecoveryCodes.Entities;
using Corely.IAM.Security.Mappers;
using Corely.Security.Hashing.Factories;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.RecoveryCodes.Processors;

internal class RecoveryCodeProcessor(
    IRepo<RecoveryCodeEntity> recoveryCodeRepo,
    IHashProviderFactory hashProviderFactory,
    ISecurityPolicyProvider securityPolicyProvider,
    TimeProvider timeProvider,
    ILogger<RecoveryCodeProcessor> logger
) : IRecoveryCodeProcessor
{
    private const string CODE_CHARACTERS = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    private readonly IRepo<RecoveryCodeEntity> _recoveryCodeRepo = recoveryCodeRepo.ThrowIfNull(
        nameof(recoveryCodeRepo)
    );
    private readonly IHashProviderFactory _hashProviderFactory = hashProviderFactory.ThrowIfNull(
        nameof(hashProviderFactory)
    );
    private readonly ISecurityPolicyProvider _securityPolicyProvider =
        securityPolicyProvider.ThrowIfNull(nameof(securityPolicyProvider));
    private readonly TimeProvider _timeProvider = timeProvider.ThrowIfNull(nameof(timeProvider));
    private readonly ILogger<RecoveryCodeProcessor> _logger = logger.ThrowIfNull(nameof(logger));

    public async Task<string[]> IssueRecoveryCodesAsync(Guid userId)
    {
        await _recoveryCodeRepo.ExecuteDeleteAsync(c => c.UserId == userId);

        var count = (await _securityPolicyProvider.GetPolicyAsync()).RecoveryCodeCount;
        var codes = new string[count];
        var entities = new RecoveryCodeEntity[count];
        for (var i = 0; i < count; i++)
        {
            var rawCode = RandomNumberGenerator.GetString(
                CODE_CHARACTERS,
                RecoveryCodeEntity.CODE_LENGTH
            );
            codes[i] = rawCode.ToDisplayRecoveryCode();
            entities[i] = new RecoveryCodeEntity
            {
                Id = Guid.CreateVersion7(),
                UserId = userId,
                CodeHash = rawCode.ToHashedValueFromPlainText(_hashProviderFactory).Hash!,
            };
        }
        await _recoveryCodeRepo.CreateAsync(entities);

        _logger.LogDebug("Recovery codes issued for UserId {UserId}", userId);
        return codes;
    }

    public async Task<bool> VerifyRecoveryCodeAsync(Guid userId, string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return false;

        var normalizedCode = code.Replace("-", string.Empty).Trim().ToUpperInvariant();
        var unusedCodes = await _recoveryCodeRepo.ListAsync(c =>
            c.UserId == userId && c.UsedUtc == null
        );

        foreach (var recoveryCode in unusedCodes)
        {
            if (recoveryCode.CodeHash.ToHashedValue(_hashProviderFactory).Verify(normalizedCode))
            {
                recoveryCode.UsedUtc = _timeProvider.GetUtcNow().UtcDateTime;
                await _recoveryCodeRepo.UpdateAsync(recoveryCode);
                _logger.LogDebug("Recovery code used for UserId {UserId}", userId);
                return true;
            }
        }

        return false;
    }

    public Task<int> CountRemainingRecoveryCodesAsync(Guid userId) =>
        _recoveryCodeRepo.CountAsync(c => c.UserId == userId && c.UsedUtc == null);

    public async Task DeleteRecoveryCodesAsync(Guid userId)
    {
        await _recoveryCodeRepo.ExecuteDeleteAsync(c => c.UserId == userId);
        _logger.LogDebug("Recovery codes deleted for UserId {UserId}", userId);
    }
}
