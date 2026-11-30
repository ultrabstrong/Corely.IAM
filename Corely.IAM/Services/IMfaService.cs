using Corely.IAM.Models;
using Corely.IAM.RecoveryCodes.Models;
using Corely.IAM.TotpAuths.Models;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Services;

public interface IMfaService
{
    Task<EnableTotpResult> EnableTotpAsync(EnableTotpRequest request);
    Task<ConfirmTotpResult> ConfirmTotpAsync(ConfirmTotpRequest request);
    Task<DisableTotpResult> DisableTotpAsync(DisableTotpRequest request);
    Task<RegenerateRecoveryCodesResult> RegenerateRecoveryCodesAsync(
        RegenerateRecoveryCodesRequest request
    );
    Task<SecondFactorStatusResult> GetSecondFactorStatusAsync();
    Task<ModifyResult> ModifyPreferredSecondFactorAsync(UpdatePreferredSecondFactorRequest request);
    Task<StartPasskeyVerificationResult> StartPasskeyReauthenticationAsync();
}
