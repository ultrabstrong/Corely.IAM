using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Registration;

internal partial class Registration : CommandBase
{
    internal class RegisterPermission(
        IRegistrationService registrationService,
        IAuthenticationService authenticationService
    ) : CommandBase("permission", "Register a new permission")
    {
        [Argument("Filepath to register permission request json", true)]
        private string RequestJsonFile { get; init; } = null!;

        [Option("-c", "--create", Description = "Create sample json file at path")]
        private bool Create { get; init; }

        protected override async Task ExecuteAsync()
        {
            if (Create)
            {
                SampleJsonFileHelper.CreateSampleMultipleRequestJson(
                    RequestJsonFile,
                    new RegisterPermissionRequest(
                        Guid.Empty,
                        "resourceType",
                        Guid.Empty,
                        Create: true,
                        Read: true,
                        Update: true,
                        Delete: true,
                        Execute: false,
                        Description: "Sample permission description"
                    )
                );
            }
            else
            {
                if (!FileExists(RequestJsonFile))
                    return;

                await RegisterPermissionAsync();
            }
        }

        private async Task RegisterPermissionAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var request = SampleJsonFileHelper.ReadMultipleRequestJson<RegisterPermissionRequest>(
                RequestJsonFile
            );
            if (request == null)
                return;

            foreach (var registerRequest in request)
            {
                var result = await registrationService.RegisterPermissionAsync(registerRequest);
                Console.WriteLine(JsonSerializer.Serialize(result));
            }
        }
    }
}
