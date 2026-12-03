using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Services;
using Corely.IAM.TotpAuths.Models;

namespace Corely.IAM.DevTools.Commands.Totp;

internal partial class Totp : CommandBase
{
    internal class Disable(IMfaService mfaService, IAuthenticationService authenticationService)
        : CommandBase("disable", "Disable TOTP for the current user")
    {
        [Argument("The TOTP code to confirm disable", true)]
        private string Code { get; init; } = null!;

        protected override async Task ExecuteAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var result = await mfaService.DisableTotpAsync(new DisableTotpRequest(Code));

            if (result.ResultCode == DisableTotpResultCode.Success)
            {
                Success("TOTP disabled successfully.");
            }
            else
            {
                Error($"Disable TOTP failed: {result.ResultCode} - {result.Message}");
            }
        }
    }
}
