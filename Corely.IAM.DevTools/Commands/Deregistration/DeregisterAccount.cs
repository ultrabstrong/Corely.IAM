using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Deregistration;

internal partial class Deregistration : CommandBase
{
    internal class DeregisterAccount(
        IDeregistrationService deregistrationService,
        IAuthenticationService authenticationService
    ) : CommandBase("account", "Deregister the currently signed-in account")
    {
        [Option("-a", "--account-id", Description = "Account ID (GUID)")]
        private string AccountId { get; init; } = null!;

        protected override async Task ExecuteAsync()
        {
            if (string.IsNullOrWhiteSpace(AccountId))
            {
                ShowHelp("--account-id is required");
                return;
            }

            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var result = await deregistrationService.DeregisterAccountAsync(
                new DeregisterAccountRequest(Guid.Parse(AccountId))
            );
            Console.WriteLine(JsonSerializer.Serialize(result));

            ClearAuthTokenFile();
        }
    }
}
