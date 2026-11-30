using Corely.Common.Extensions;
using Corely.IAM.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Totp;

internal partial class Totp : CommandBase
{
    internal class Status : CommandBase
    {
        private readonly IMfaService _mfaService;
        private readonly IAuthenticationService _authenticationService;

        public Status(IMfaService mfaService, IAuthenticationService authenticationService)
            : base("status", "Show second factor status for the current user")
        {
            _mfaService = mfaService.ThrowIfNull(nameof(mfaService));
            _authenticationService = authenticationService.ThrowIfNull(
                nameof(authenticationService)
            );
        }

        protected override async Task ExecuteAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(_authenticationService))
                return;

            var result = await _mfaService.GetSecondFactorStatusAsync();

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
