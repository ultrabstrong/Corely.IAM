using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Deregistration;

internal partial class Deregistration : CommandBase
{
    internal class DeregisterUsersFromGroup(
        IDeregistrationService deregistrationService,
        IAuthenticationService authenticationService
    ) : CommandBase("users-from-group", "Deregister users from a group")
    {
        [Argument("Filepath to deregister users from group request json", true)]
        private string RequestJsonFile { get; init; } = null!;

        [Option("-c", "--create", Description = "Create sample json file at path")]
        private bool Create { get; init; }

        protected override async Task ExecuteAsync()
        {
            if (Create)
            {
                SampleJsonFileHelper.CreateSampleMultipleRequestJson(
                    RequestJsonFile,
                    new DeregisterUsersFromGroupRequest([Guid.Empty], Guid.Empty, Guid.Empty)
                );
            }
            else
            {
                if (!FileExists(RequestJsonFile))
                    return;

                await DeregisterUsersFromGroupAsync();
            }
        }

        private async Task DeregisterUsersFromGroupAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var request =
                SampleJsonFileHelper.ReadMultipleRequestJson<DeregisterUsersFromGroupRequest>(
                    RequestJsonFile
                );
            if (request == null)
                return;

            foreach (var deregisterRequest in request)
            {
                var result = await deregistrationService.DeregisterUsersFromGroupAsync(
                    deregisterRequest
                );
                Console.WriteLine(JsonSerializer.Serialize(result));
            }
        }
    }
}
