using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Services;
using Corely.IAM.TotpAuths.Models;

namespace Corely.IAM.DevTools.Commands.Totp;

internal partial class Totp : CommandBase
{
    internal class Enable(IMfaService mfaService, IAuthenticationService authenticationService)
        : CommandBase("enable", "Enable TOTP setup for the current user")
    {
        [Argument("A recovery code, when the user already has a passkey", false)]
        private string? SecondFactorCode { get; init; }

        protected override async Task ExecuteAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var result = await mfaService.EnableTotpAsync(new EnableTotpRequest(SecondFactorCode));

            if (result.ResultCode == EnableTotpResultCode.Success)
            {
                Success("TOTP enabled successfully.");
                Info($"Secret: {result.Secret}");
                Info($"Setup URI: {result.SetupUri}");
                Info("Recovery codes:");
                foreach (var code in result.RecoveryCodes ?? [])
                {
                    Info($"  {code}");
                }
            }
            else
            {
                Error($"Enable TOTP failed: {result.ResultCode} - {result.Message}");
            }
        }
    }
}
