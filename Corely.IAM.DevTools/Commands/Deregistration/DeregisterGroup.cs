using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Deregistration;

internal partial class Deregistration : CommandBase
{
    internal class DeregisterGroup(
        IDeregistrationService deregistrationService,
        IAuthenticationService authenticationService
    ) : CommandBase("group", "Deregister a group")
    {
        [Argument("Filepath to deregister group request json", true)]
        private string RequestJsonFile { get; init; } = null!;

        [Option("-c", "--create", Description = "Create sample json file at path")]
        private bool Create { get; init; }

        protected override async Task ExecuteAsync()
        {
            if (Create)
            {
                SampleJsonFileHelper.CreateSampleMultipleRequestJson(
                    RequestJsonFile,
                    new DeregisterGroupRequest(Guid.Empty, Guid.Empty)
                );
            }
            else
            {
                if (!FileExists(RequestJsonFile))
                    return;

                await DeregisterGroupAsync();
            }
        }

        private async Task DeregisterGroupAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var request = SampleJsonFileHelper.ReadMultipleRequestJson<DeregisterGroupRequest>(
                RequestJsonFile
            );
            if (request == null)
                return;

            foreach (var deregisterRequest in request)
            {
                var result = await deregistrationService.DeregisterGroupAsync(deregisterRequest);
                Console.WriteLine(JsonSerializer.Serialize(result));
            }
        }
    }
}
