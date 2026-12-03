using Corely.IAM.PasswordRecoveries.Models;
using Corely.IAM.PasswordRecoveries.Processors;

namespace Corely.IAM.Services;

internal class PasswordRecoveryService(IPasswordRecoveryProcessor passwordRecoveryProcessor)
    : IPasswordRecoveryService
{
    public Task<RequestPasswordRecoveryResult> RequestPasswordRecoveryAsync(
        RequestPasswordRecoveryRequest request
    ) => passwordRecoveryProcessor.RequestPasswordRecoveryAsync(request);

    public Task<ValidatePasswordRecoveryTokenResult> ValidatePasswordRecoveryTokenAsync(
        ValidatePasswordRecoveryTokenRequest request
    ) => passwordRecoveryProcessor.ValidatePasswordRecoveryTokenAsync(request);

    public Task<ResetPasswordWithRecoveryResult> ResetPasswordWithRecoveryAsync(
        ResetPasswordWithRecoveryRequest request
    ) => passwordRecoveryProcessor.ResetPasswordWithRecoveryAsync(request);
}
