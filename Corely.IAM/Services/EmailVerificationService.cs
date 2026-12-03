using Corely.IAM.EmailVerifications.Models;
using Corely.IAM.EmailVerifications.Processors;
using Corely.IAM.Users.Providers;

namespace Corely.IAM.Services;

internal class EmailVerificationService(
    IEmailVerificationProcessor emailVerificationProcessor,
    IUserContextProvider userContextProvider
) : IEmailVerificationService
{
    public Task<RequestEmailVerificationResult> RequestEmailVerificationAsync() =>
        emailVerificationProcessor.RequestForUserAsync(
            userContextProvider.GetUserContext()!.User!.Id
        );

    public Task<RequestEmailVerificationResult> RequestEmailVerificationForUserAsync(Guid userId) =>
        emailVerificationProcessor.RequestForUserAsync(userId);

    public Task<RequestEmailVerificationResult> ResendEmailVerificationAsync(
        string challengeToken
    ) => emailVerificationProcessor.RequestForChallengeAsync(challengeToken);

    public Task<GetEmailVerificationStatusResult> GetEmailVerificationStatusAsync(
        string challengeToken
    ) => emailVerificationProcessor.GetStatusAsync(challengeToken);

    public Task<RejectEmailVerificationResult> RejectEmailVerificationAsync(
        VerifyEmailRequest request
    ) => emailVerificationProcessor.RejectAsync(request);

    public Task<VerifyEmailResult> VerifyEmailAsync(VerifyEmailRequest request) =>
        emailVerificationProcessor.VerifyEmailAsync(request);
}
