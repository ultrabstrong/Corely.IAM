using Corely.IAM.EmailVerifications.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.Users.Providers;

namespace Corely.IAM.Services;

internal class EmailVerificationServiceAuthorizationDecorator(
    IEmailVerificationService inner,
    IAuthorizationProvider authorizationProvider,
    IUserContextProvider userContextProvider
) : IEmailVerificationService
{
    public async Task<RequestEmailVerificationResult> RequestEmailVerificationAsync() =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.RequestEmailVerificationAsync()
            : Unauthorized();

    public async Task<RequestEmailVerificationResult> RequestEmailVerificationForUserAsync(
        Guid userId
    ) =>
        userContextProvider.GetUserContext()?.IsSystemContext == true
            ? await inner.RequestEmailVerificationForUserAsync(userId)
            : Unauthorized();

    public Task<RequestEmailVerificationResult> ResendEmailVerificationAsync(
        string challengeToken
    ) => inner.ResendEmailVerificationAsync(challengeToken);

    public Task<GetEmailVerificationStatusResult> GetEmailVerificationStatusAsync(
        string challengeToken
    ) => inner.GetEmailVerificationStatusAsync(challengeToken);

    public Task<RejectEmailVerificationResult> RejectEmailVerificationAsync(
        VerifyEmailRequest request
    ) => inner.RejectEmailVerificationAsync(request);

    public Task<VerifyEmailResult> VerifyEmailAsync(VerifyEmailRequest request) =>
        inner.VerifyEmailAsync(request);

    private static RequestEmailVerificationResult Unauthorized() =>
        new(RequestEmailVerificationResultCode.UnauthorizedError, "Unauthorized");
}
