using Corely.IAM.Security.Providers;
using Corely.IAM.TotpAuths.Models;

namespace Corely.IAM.TotpAuths.Processors;

internal class TotpAuthProcessorAuthorizationDecorator(
    ITotpAuthProcessor inner,
    IAuthorizationProvider authorizationProvider
) : ITotpAuthProcessor
{
    public async Task<EnableTotpResult> EnableTotpAsync(
        Guid userId,
        string issuer,
        string userLabel
    ) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await inner.EnableTotpAsync(userId, issuer, userLabel)
            : new EnableTotpResult(
                EnableTotpResultCode.UnauthorizedError,
                "Unauthorized",
                null,
                null,
                null
            );

    public async Task<ConfirmTotpResult> ConfirmTotpAsync(Guid userId, string code) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await inner.ConfirmTotpAsync(userId, code)
            : new ConfirmTotpResult(ConfirmTotpResultCode.UnauthorizedError, "Unauthorized");

    public async Task<DisableTotpResult> DisableTotpAsync(Guid userId, string code) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await inner.DisableTotpAsync(userId, code)
            : new DisableTotpResult(DisableTotpResultCode.UnauthorizedError, "Unauthorized");

    public Task<bool> VerifyTotpCodeAsync(Guid userId, string code) =>
        inner.VerifyTotpCodeAsync(userId, code);

    public Task<bool> IsTotpEnabledAsync(Guid userId) => inner.IsTotpEnabledAsync(userId);
}
