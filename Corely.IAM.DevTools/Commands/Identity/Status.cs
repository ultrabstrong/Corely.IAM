using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Identity;

internal partial class Identity : CommandBase
{
    internal class Status(
        IFederatedIdentityService federatedIdentityService,
        IAuthenticationService authenticationService
    ) : CommandBase("status", "Show the sign in methods of the current user")
    {
        protected override async Task ExecuteAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var result = await federatedIdentityService.GetAuthMethodsAsync();

            Info($"Has password: {result.HasBasicAuth}");
            foreach (var identity in result.LinkedIdentities)
            {
                Info($"{identity.Type}: {identity.Email ?? "no email"}");
            }
        }
    }
}
