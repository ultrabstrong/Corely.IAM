using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Password;

internal partial class Password : CommandBase
{
    internal class Modify(
        IModificationService modificationService,
        IAuthenticationService authenticationService
    ) : CommandBase("modify", "Change the current user's password")
    {
        [Argument("The current password", true)]
        private string CurrentPassword { get; init; } = null!;

        [Argument("The new password", true)]
        private string NewPassword { get; init; } = null!;

        [Argument("TOTP or recovery code, when TOTP is enabled", false)]
        private string? Code { get; init; }

        protected override async Task ExecuteAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var result = await modificationService.ModifyPasswordAsync(
                new ModifyPasswordRequest(CurrentPassword, NewPassword, Code)
            );

            if (result.ResultCode == ModifyPasswordResultCode.Success)
            {
                Success("Password modified successfully.");
            }
            else
            {
                Error($"Modify password failed: {result.ResultCode} - {result.Message}");
            }
        }
    }
}
