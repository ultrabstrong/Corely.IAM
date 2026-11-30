using Corely.Common.Extensions;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.RecoveryCodes.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Totp;

internal partial class Totp : CommandBase
{
    internal class RegenerateCodes : CommandBase
    {
        [Argument("An authenticator or recovery code proving it is you", true)]
        private string SecondFactorCode { get; init; } = null!;

        private readonly IMfaService _mfaService;
        private readonly IAuthenticationService _authenticationService;

        public RegenerateCodes(IMfaService mfaService, IAuthenticationService authenticationService)
            : base("regenerate-codes", "Regenerate recovery codes")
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

            var result = await _mfaService.RegenerateRecoveryCodesAsync(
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
