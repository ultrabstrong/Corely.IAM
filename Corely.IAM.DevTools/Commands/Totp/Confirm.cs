using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Services;
using Corely.IAM.TotpAuths.Models;

namespace Corely.IAM.DevTools.Commands.Totp;

internal partial class Totp : CommandBase
{
    internal class Confirm(IMfaService mfaService, IAuthenticationService authenticationService)
        : CommandBase("confirm", "Confirm TOTP setup with a code")
    {
        [Argument("The TOTP code to confirm setup", true)]
        private string Code { get; init; } = null!;

        protected override async Task ExecuteAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var result = await mfaService.ConfirmTotpAsync(new ConfirmTotpRequest(Code));

            if (result.ResultCode == ConfirmTotpResultCode.Success)
            {
                Success("TOTP confirmed successfully.");
            }
            else
            {
                Error($"Confirm TOTP failed: {result.ResultCode} - {result.Message}");
            }
        }
    }
}
