using Corely.IAM.EmailVerifications.Models;
using Corely.IAM.Extensions;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.EmailVerifications.Processors;

internal class EmailVerificationProcessorTelemetryDecorator(
    IEmailVerificationProcessor inner,
    ILogger<EmailVerificationProcessorTelemetryDecorator> logger
) : IEmailVerificationProcessor
{
    private const string NAME = nameof(EmailVerificationProcessor);

    public Task<RequestEmailVerificationResult> RequestForUserAsync(Guid userId) =>
        logger.ExecuteWithLoggingAsync(NAME, userId, () => inner.RequestForUserAsync(userId));

    public Task<RequestEmailVerificationResult> RequestEmailChangeAsync(
        Guid userId,
        string newEmail
    ) =>
        logger.ExecuteWithLoggingAsync(
            NAME,
            userId,
            () => inner.RequestEmailChangeAsync(userId, newEmail)
        );

    public Task<RequestEmailVerificationResult> RequestForChallengeAsync(string challengeToken) =>
        logger.ExecuteWithLoggingAsync(NAME, () => inner.RequestForChallengeAsync(challengeToken));

    public Task<VerifyEmailResult> VerifyEmailAsync(VerifyEmailRequest request) =>
        logger.ExecuteWithLoggingAsync(
            NAME,
            () => inner.VerifyEmailAsync(request),
            logResult: true
        );

    public Task<RejectEmailVerificationResult> RejectAsync(VerifyEmailRequest request) =>
        logger.ExecuteWithLoggingAsync(NAME, () => inner.RejectAsync(request), logResult: true);

    public Task<GetEmailVerificationStatusResult> GetStatusAsync(string challengeToken) =>
        logger.ExecuteWithLoggingAsync(
            NAME,
            () => inner.GetStatusAsync(challengeToken),
            logResult: true
        );

    public Task<string> CreateChallengeAsync(Guid userId, string deviceId, Guid? accountId) =>
        logger.ExecuteWithLoggingAsync(
            NAME,
            userId,
            () => inner.CreateChallengeAsync(userId, deviceId, accountId)
        );

    public Task<EmailVerificationChallengeOutcome> CompleteChallengeAsync(string challengeToken) =>
        logger.ExecuteWithLoggingAsync(
            NAME,
            () => inner.CompleteChallengeAsync(challengeToken),
            logResult: true
        );

    public Task MarkVerifiedAsync(Guid userId, EmailProof proof, Guid? keptIdentityId = null) =>
        logger.ExecuteWithLoggingAsync(
            NAME,
            userId,
            () => inner.MarkVerifiedAsync(userId, proof, keptIdentityId)
        );

    public Task<bool> MustConfirmEmailAsync(Guid userId) =>
        logger.ExecuteWithLoggingAsync(
            NAME,
            userId,
            () => inner.MustConfirmEmailAsync(userId),
            logResult: true
        );

    public Task<bool> ReplaceUnconfirmedHolderAsync(string email) =>
        logger.ExecuteWithLoggingAsync(
            NAME,
            () => inner.ReplaceUnconfirmedHolderAsync(email),
            logResult: true
        );
}
