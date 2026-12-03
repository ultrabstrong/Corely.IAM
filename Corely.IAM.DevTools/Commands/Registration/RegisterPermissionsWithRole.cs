using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Registration;

internal partial class Registration : CommandBase
{
    internal class RegisterPermissionsWithRole(
        IRegistrationService registrationService,
        IAuthenticationService authenticationService
    ) : CommandBase("permissions-with-role", "Register permissions with role")
    {
        [Argument("Filepath to register permissions with role request json", true)]
        private string RequestJsonFile { get; init; } = null!;

        [Option("-c", "--create", Description = "Create sample json file at path")]
        private bool Create { get; init; }

        protected override async Task ExecuteAsync()
        {
            if (Create)
            {
                SampleJsonFileHelper.CreateSampleMultipleRequestJson(
                    RequestJsonFile,
                    new RegisterPermissionsWithRoleRequest([Guid.Empty], Guid.Empty, Guid.Empty)
                );
            }
            else
            {
                if (!FileExists(RequestJsonFile))
                    return;

                await RegisterPermissionsWithRoleAsync();
            }
        }

        private async Task RegisterPermissionsWithRoleAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var request =
                SampleJsonFileHelper.ReadMultipleRequestJson<RegisterPermissionsWithRoleRequest>(
                    RequestJsonFile
                );
            if (request == null)
                return;

            foreach (var registerRequest in request)
            {
                var result = await registrationService.RegisterPermissionsWithRoleAsync(
                    registerRequest
                );
                Console.WriteLine(JsonSerializer.Serialize(result));
            }
        }
    }
}
