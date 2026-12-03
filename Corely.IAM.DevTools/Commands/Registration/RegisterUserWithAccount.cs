using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Registration;

internal partial class Registration : CommandBase
{
    internal class RegisterUserWithAccount(
        IRegistrationService registrationService,
        IAuthenticationService authenticationService
    ) : CommandBase("user-with-account", "Register an existing user with an existing account")
    {
        [Argument("Filepath to register user with account request json", true)]
        private string RequestJsonFile { get; init; } = null!;

        [Option("-c", "--create", Description = "Create sample json file at path")]
        private bool Create { get; init; }

        protected override async Task ExecuteAsync()
        {
            if (Create)
            {
                SampleJsonFileHelper.CreateSampleMultipleRequestJson(
                    RequestJsonFile,
                    new RegisterUserWithAccountRequest(Guid.Empty, Guid.Empty)
                );
            }
            else
            {
                if (!FileExists(RequestJsonFile))
                    return;

                await RegisterUserWithAccountAsync();
            }
        }

        private async Task RegisterUserWithAccountAsync()
        {
            authenticationService.AuthenticateAsSystem("devtools");

            var request =
                SampleJsonFileHelper.ReadMultipleRequestJson<RegisterUserWithAccountRequest>(
                    RequestJsonFile
                );
            if (request == null)
                return;

            foreach (var registerRequest in request)
            {
                var result = await registrationService.RegisterUserWithAccountAsync(
                    registerRequest
                );
                Console.WriteLine(JsonSerializer.Serialize(result));
            }
        }
    }
}
