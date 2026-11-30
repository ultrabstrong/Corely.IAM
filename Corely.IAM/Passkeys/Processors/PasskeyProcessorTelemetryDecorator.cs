using Corely.Common.Extensions;
using Corely.IAM.Extensions;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Passkeys.Processors;

internal class PasskeyProcessorTelemetryDecorator(
    IPasskeyProcessor inner,
    ILogger<PasskeyProcessorTelemetryDecorator> logger
) : IPasskeyProcessor
{
    private readonly IPasskeyProcessor _inner = inner.ThrowIfNull(nameof(inner));
    private readonly ILogger<PasskeyProcessorTelemetryDecorator> _logger = logger.ThrowIfNull(
        nameof(logger)
    );

    public async Task<StartPasskeyRegistrationResult> StartPasskeyRegistrationAsync(Guid userId) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new { userId },
            () => _inner.StartPasskeyRegistrationAsync(userId),
            logResult: false
        );

    public async Task<RegisterPasskeyResult> RegisterPasskeyAsync(
        Guid userId,
        RegisterPasskeyRequest request
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new { userId, request.Name },
            () => _inner.RegisterPasskeyAsync(userId, request),
            logResult: true
        );

    public async Task<RetrieveSingleResult<List<Passkey>>> ListPasskeysAsync(Guid userId) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new { userId },
            () => _inner.ListPasskeysAsync(userId),
            logResult: true
        );

    public async Task<ModifyResult> ModifyPasskeyAsync(Guid userId, UpdatePasskeyRequest request) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new { userId, request },
            () => _inner.ModifyPasskeyAsync(userId, request),
            logResult: true
        );

    public async Task<DeregisterPasskeyResult> DeregisterPasskeyAsync(
        Guid userId,
        Guid passkeyId
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new { userId, passkeyId },
            () => _inner.DeregisterPasskeyAsync(userId, passkeyId),
            logResult: true
        );

    public async Task<StartPasskeyVerificationResult> StartPasskeyVerificationAsync(
        Guid userId,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new
            {
                userId,
                purpose,
                mfaChallengeId,
            },
            () => _inner.StartPasskeyVerificationAsync(userId, purpose, mfaChallengeId),
            logResult: false
        );

    public async Task<bool> VerifyPasskeyAsync(
        Guid userId,
        PasskeyAssertion assertion,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId
    ) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new
            {
                userId,
                purpose,
                mfaChallengeId,
            },
            () => _inner.VerifyPasskeyAsync(userId, assertion, purpose, mfaChallengeId),
            logResult: true
        );

    public async Task<int> CountPasskeysAsync(Guid userId) =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new { userId },
            () => _inner.CountPasskeysAsync(userId),
            logResult: true
        );

    public async Task<int> CountPasskeyOnlyUsersAsync() =>
        await _logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            _inner.CountPasskeyOnlyUsersAsync,
            logResult: true
        );
}
