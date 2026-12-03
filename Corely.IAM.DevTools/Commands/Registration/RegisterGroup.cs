using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Registration;

internal partial class Registration : CommandBase
{
    internal class RegisterGroup(
        IRegistrationService registrationService,
        IAuthenticationService authenticationService
    ) : CommandBase("group", "Register a new group")
    {
        [Argument("Filepath to register group request json", true)]
        private string RequestJsonFile { get; init; } = null!;

        [Option("-c", "--create", Description = "Create sample json file at path")]
        private bool Create { get; init; }

        protected override async Task ExecuteAsync()
        {
            if (Create)
            {
                SampleJsonFileHelper.CreateSampleMultipleRequestJson(
                    RequestJsonFile,
                    new RegisterGroupRequest("groupName", Guid.Empty)
                );
            }
            else
            {
                if (!FileExists(RequestJsonFile))
                    return;

                await RegisterGroupAsync();
            }
        }

        private async Task RegisterGroupAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var request = SampleJsonFileHelper.ReadMultipleRequestJson<RegisterGroupRequest>(
                RequestJsonFile
            );
            if (request == null)
                return;

            foreach (var registerRequest in request)
            {
                var result = await registrationService.RegisterGroupAsync(registerRequest);
                Console.WriteLine(JsonSerializer.Serialize(result));
            }
        }
    }
}
