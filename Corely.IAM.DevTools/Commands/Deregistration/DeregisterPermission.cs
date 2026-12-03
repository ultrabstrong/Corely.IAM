using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Deregistration;

internal partial class Deregistration : CommandBase
{
    internal class DeregisterPermission(
        IDeregistrationService deregistrationService,
        IAuthenticationService authenticationService
    ) : CommandBase("permission", "Deregister a permission")
    {
        [Argument("Filepath to deregister permission request json", true)]
        private string RequestJsonFile { get; init; } = null!;

        [Option("-c", "--create", Description = "Create sample json file at path")]
        private bool Create { get; init; }

        protected override async Task ExecuteAsync()
        {
            if (Create)
            {
                SampleJsonFileHelper.CreateSampleMultipleRequestJson(
                    RequestJsonFile,
                    new DeregisterPermissionRequest(Guid.Empty, Guid.Empty)
                );
            }
            else
            {
                if (!FileExists(RequestJsonFile))
                    return;

                await DeregisterPermissionAsync();
            }
        }

        private async Task DeregisterPermissionAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var request = SampleJsonFileHelper.ReadMultipleRequestJson<DeregisterPermissionRequest>(
                RequestJsonFile
            );
            if (request == null)
                return;

            foreach (var deregisterRequest in request)
            {
                var result = await deregistrationService.DeregisterPermissionAsync(
                    deregisterRequest
                );
                Console.WriteLine(JsonSerializer.Serialize(result));
            }
        }
    }
}
