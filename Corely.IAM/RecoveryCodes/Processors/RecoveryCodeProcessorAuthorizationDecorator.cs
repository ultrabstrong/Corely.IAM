using Corely.IAM.Security.Providers;

namespace Corely.IAM.RecoveryCodes.Processors;

internal class RecoveryCodeProcessorAuthorizationDecorator(
    IRecoveryCodeProcessor inner,
    IAuthorizationProvider authorizationProvider
) : IRecoveryCodeProcessor
{
    public async Task<string[]> IssueRecoveryCodesAsync(Guid userId) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await inner.IssueRecoveryCodesAsync(userId)
            : [];

    public Task<bool> VerifyRecoveryCodeAsync(Guid userId, string code) =>
        inner.VerifyRecoveryCodeAsync(userId, code);

    public async Task<int> CountRemainingRecoveryCodesAsync(Guid userId) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await inner.CountRemainingRecoveryCodesAsync(userId)
            : 0;

    public async Task DeleteRecoveryCodesAsync(Guid userId)
    {
        if (authorizationProvider.IsAuthorizedForOwnUser(userId))
            await inner.DeleteRecoveryCodesAsync(userId);
    }
}
