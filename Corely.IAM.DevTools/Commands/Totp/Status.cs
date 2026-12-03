using Corely.IAM.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Totp;

internal partial class Totp : CommandBase
{
    internal class Status(IMfaService mfaService, IAuthenticationService authenticationService)
        : CommandBase("status", "Show second factor status for the current user")
    {
        protected override async Task ExecuteAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var result = await mfaService.GetSecondFactorStatusAsync();

            if (result.ResultCode == SecondFactorStatusResultCode.Success)
            {
                Info($"TOTP enabled: {result.TotpEnabled}");
                Info($"Passkeys: {result.PasskeyCount}");
                Info($"Remaining recovery codes: {result.RemainingRecoveryCodes}");
            }
            else
            {
                Error($"Get second factor status failed: {result.ResultCode} - {result.Message}");
            }
        }
    }
}
