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
    public async Task<StartPasskeyRegistrationResult> StartPasskeyRegistrationAsync(Guid userId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new { userId },
            () => inner.StartPasskeyRegistrationAsync(userId),
            logResult: false
        );

    public async Task<RegisterPasskeyResult> RegisterPasskeyAsync(
        Guid userId,
        RegisterPasskeyRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new { userId, request.Name },
            () => inner.RegisterPasskeyAsync(userId, request),
            logResult: true
        );

    public async Task<RetrieveSingleResult<List<Passkey>>> ListPasskeysAsync(Guid userId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new { userId },
            () => inner.ListPasskeysAsync(userId),
            logResult: true
        );

    public async Task<ModifyResult> ModifyPasskeyAsync(Guid userId, UpdatePasskeyRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new { userId, request },
            () => inner.ModifyPasskeyAsync(userId, request),
            logResult: true
        );

    public async Task<DeregisterPasskeyResult> DeregisterPasskeyAsync(
        Guid userId,
        Guid passkeyId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new { userId, passkeyId },
            () => inner.DeregisterPasskeyAsync(userId, passkeyId),
            logResult: true
        );

    public async Task<StartPasskeyVerificationResult> StartPasskeyVerificationAsync(
        Guid userId,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new
            {
                userId,
                purpose,
                mfaChallengeId,
            },
            () => inner.StartPasskeyVerificationAsync(userId, purpose, mfaChallengeId),
            logResult: false
        );

    public async Task<bool> VerifyPasskeyAsync(
        Guid userId,
        PasskeyAssertion assertion,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new
            {
                userId,
                purpose,
                mfaChallengeId,
            },
            () => inner.VerifyPasskeyAsync(userId, assertion, purpose, mfaChallengeId),
            logResult: true
        );

    public async Task<int> CountPasskeysAsync(Guid userId) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            new { userId },
            () => inner.CountPasskeysAsync(userId),
            logResult: true
        );

    public async Task<int> CountPasskeyOnlyUsersAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(PasskeyProcessor),
            inner.CountPasskeyOnlyUsersAsync,
            logResult: true
        );
}
