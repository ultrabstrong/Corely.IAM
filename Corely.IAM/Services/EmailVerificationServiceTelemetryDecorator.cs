using Corely.IAM.EmailVerifications.Models;
using Corely.IAM.Extensions;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Services;

internal class EmailVerificationServiceTelemetryDecorator(
    IEmailVerificationService inner,
    ILogger<EmailVerificationServiceTelemetryDecorator> logger
) : IEmailVerificationService
{
    public async Task<RequestEmailVerificationResult> RequestEmailVerificationAsync() =>
        await logger.ExecuteWithLoggingAsync(
            nameof(EmailVerificationService),
            () => inner.RequestEmailVerificationAsync(),
            logResult: false
        );

    public async Task<RequestEmailVerificationResult> RequestEmailVerificationForUserAsync(
        Guid userId
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(EmailVerificationService),
            userId,
            () => inner.RequestEmailVerificationForUserAsync(userId),
            logResult: false
        );

    public async Task<RequestEmailVerificationResult> ResendEmailVerificationAsync(
        string challengeToken
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(EmailVerificationService),
            () => inner.ResendEmailVerificationAsync(challengeToken),
            logResult: false
        );

    public async Task<GetEmailVerificationStatusResult> GetEmailVerificationStatusAsync(
        string challengeToken
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(EmailVerificationService),
            () => inner.GetEmailVerificationStatusAsync(challengeToken),
            logResult: true
        );

    public async Task<RejectEmailVerificationResult> RejectEmailVerificationAsync(
        VerifyEmailRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(EmailVerificationService),
            () => inner.RejectEmailVerificationAsync(request),
            logResult: true
        );

    public async Task<VerifyEmailResult> VerifyEmailAsync(VerifyEmailRequest request) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(EmailVerificationService),
            () => inner.VerifyEmailAsync(request),
            logResult: true
        );
}
