using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Password;

internal partial class Password : CommandBase
{
    internal class Register(
        IRegistrationService registrationService,
        IAuthenticationService authenticationService
    ) : CommandBase("register", "Add a password for the current user")
    {
        [Argument("The new password", true)]
        private string NewPassword { get; init; } = null!;

        [Argument("TOTP or recovery code, when TOTP is enabled", false)]
        private string? Code { get; init; }

        protected override async Task ExecuteAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var result = await registrationService.RegisterPasswordAsync(
                new RegisterPasswordRequest(NewPassword, Code)
            );

            if (result.ResultCode == RegisterPasswordResultCode.Success)
            {
                Success("Password registered successfully.");
            }
            else
            {
                Error($"Register password failed: {result.ResultCode} - {result.Message}");
            }
        }
    }
}
