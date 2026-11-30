using Corely.Common.Extensions;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.RecoveryCodes.Processors;

internal class RecoveryCodeProcessorAuthorizationDecorator(
    IRecoveryCodeProcessor inner,
    IAuthorizationProvider authorizationProvider
) : IRecoveryCodeProcessor
{
    private readonly IRecoveryCodeProcessor _inner = inner.ThrowIfNull(nameof(inner));
    private readonly IAuthorizationProvider _authorizationProvider =
        authorizationProvider.ThrowIfNull(nameof(authorizationProvider));

    public async Task<string[]> IssueRecoveryCodesAsync(Guid userId) =>
        _authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await _inner.IssueRecoveryCodesAsync(userId)
            : [];

    public Task<bool> VerifyRecoveryCodeAsync(Guid userId, string code) =>
        _inner.VerifyRecoveryCodeAsync(userId, code);

    public async Task<int> CountRemainingRecoveryCodesAsync(Guid userId) =>
        _authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await _inner.CountRemainingRecoveryCodesAsync(userId)
            : 0;

    public async Task DeleteRecoveryCodesAsync(Guid userId)
    {
        if (_authorizationProvider.IsAuthorizedForOwnUser(userId))
            await _inner.DeleteRecoveryCodesAsync(userId);
    }
}
