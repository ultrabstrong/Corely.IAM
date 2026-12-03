using System.Text.Json;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Deregistration;

internal partial class Deregistration : CommandBase
{
    internal class DeregisterUser(
        IDeregistrationService deregistrationService,
        IAuthenticationService authenticationService
    ) : CommandBase("user", "Deregister a user")
    {
        protected override async Task ExecuteAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var result = await deregistrationService.DeregisterUserAsync();
            Console.WriteLine(JsonSerializer.Serialize(result));
            ClearAuthTokenFile();
        }
    }
}
