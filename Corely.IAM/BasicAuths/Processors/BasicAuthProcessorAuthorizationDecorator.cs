using Corely.IAM.BasicAuths.Models;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.BasicAuths.Processors;

internal class BasicAuthProcessorAuthorizationDecorator(
    IBasicAuthProcessor inner,
    IAuthorizationProvider authorizationProvider
) : IBasicAuthProcessor
{
    public Task<CreateBasicAuthResult> CreateBasicAuthAsync(CreateBasicAuthRequest request)
    {
        return inner.CreateBasicAuthAsync(request);
    }

    public async Task<UpdateBasicAuthResult> UpdateBasicAuthAsync(UpdateBasicAuthRequest request) =>
        authorizationProvider.IsAuthorizedForOwnUser(request.UserId)
            ? await inner.UpdateBasicAuthAsync(request)
            : new UpdateBasicAuthResult(
                UpdateBasicAuthResultCode.UnauthorizedError,
                $"Unauthorized to update basic auth for user {request.UserId}"
            );

    public Task<VerifyBasicAuthResult> VerifyBasicAuthAsync(VerifyBasicAuthRequest request)
    {
        return inner.VerifyBasicAuthAsync(request);
    }

    public async Task<DeleteBasicAuthResult> DeleteBasicAuthAsync(Guid userId) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await inner.DeleteBasicAuthAsync(userId)
            : new DeleteBasicAuthResult(
                DeleteBasicAuthResultCode.UnauthorizedError,
                $"Unauthorized to delete basic auth for user {userId}"
            );
}
