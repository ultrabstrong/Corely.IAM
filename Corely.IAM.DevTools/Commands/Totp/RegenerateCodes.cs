using Corely.IAM.DevTools.Attributes;
using Corely.IAM.RecoveryCodes.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Totp;

internal partial class Totp : CommandBase
{
    internal class RegenerateCodes(
        IMfaService mfaService,
        IAuthenticationService authenticationService
    ) : CommandBase("regenerate-codes", "Regenerate recovery codes")
    {
        [Argument("An authenticator or recovery code proving it is you", true)]
        private string SecondFactorCode { get; init; } = null!;

        protected override async Task ExecuteAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var result = await mfaService.RegenerateRecoveryCodesAsync(
                new RegenerateRecoveryCodesRequest(SecondFactorCode)
            );

            if (result.ResultCode == RegenerateRecoveryCodesResultCode.Success)
            {
                Success("Recovery codes regenerated successfully.");
                Info("New recovery codes:");
                foreach (var code in result.RecoveryCodes!)
                {
                    Info($"  {code}");
                }
            }
            else
            {
                Error($"Regenerate recovery codes failed: {result.ResultCode} - {result.Message}");
            }
        }
    }
}
