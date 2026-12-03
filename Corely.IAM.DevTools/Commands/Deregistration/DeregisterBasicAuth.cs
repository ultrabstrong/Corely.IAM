using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Deregistration;

internal partial class Deregistration : CommandBase
{
    internal class DeregisterBasicAuth(
        IDeregistrationService deregistrationService,
        IAuthenticationService authenticationService
    ) : CommandBase("basic-auth", "Remove password authentication for the current user")
    {
        [Argument("The current password", true)]
        private string CurrentPassword { get; init; } = null!;

        [Argument("TOTP or recovery code, when TOTP is enabled", false)]
        private string? Code { get; init; }

        protected override async Task ExecuteAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var result = await deregistrationService.DeregisterBasicAuthAsync(
                new DeregisterBasicAuthRequest(CurrentPassword, Code)
            );

            if (result.ResultCode == DeregisterBasicAuthResultCode.Success)
            {
                Success("Basic auth removed successfully.");
            }
            else
            {
                Error($"{result.ResultCode}: {result.Message}");
            }
        }
    }
}
