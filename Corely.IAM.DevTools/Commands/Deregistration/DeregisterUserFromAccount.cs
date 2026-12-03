using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Deregistration;

internal partial class Deregistration : CommandBase
{
    internal class DeregisterUserFromAccount(
        IDeregistrationService deregistrationService,
        IAuthenticationService authenticationService
    ) : CommandBase("user-from-account", "Deregister a user from an account")
    {
        [Argument("Filepath to deregister user from account request json", true)]
        private string RequestJsonFile { get; init; } = null!;

        [Option("-c", "--create", Description = "Create sample json file at path")]
        private bool Create { get; init; }

        protected override async Task ExecuteAsync()
        {
            if (Create)
            {
                SampleJsonFileHelper.CreateSampleMultipleRequestJson(
                    RequestJsonFile,
                    new DeregisterUserFromAccountRequest(Guid.Empty, Guid.Empty)
                );
            }
            else
            {
                if (!FileExists(RequestJsonFile))
                    return;

                await DeregisterUserFromAccountAsync();
            }
        }

        private async Task DeregisterUserFromAccountAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var request =
                SampleJsonFileHelper.ReadMultipleRequestJson<DeregisterUserFromAccountRequest>(
                    RequestJsonFile
                );
            if (request == null)
                return;

            foreach (var deregisterRequest in request)
            {
                var result = await deregistrationService.DeregisterUserFromAccountAsync(
                    deregisterRequest
                );
                Console.WriteLine(JsonSerializer.Serialize(result));
            }
        }
    }
}
