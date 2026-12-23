using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Security.Models;
using Corely.IAM.Services;
using Corely.IAM.Users.Models;

namespace Corely.IAM.DevTools.Commands.Modification;

internal partial class Modification : CommandBase
{
    internal class ModifyUser(
        IModificationService modificationService,
        IAuthenticationService authenticationService
    ) : CommandBase("user", "Update a user")
    {
        [Argument("Filepath to update user request json", true)]
        private string RequestJsonFile { get; init; } = null!;

        [Option("-c", "--create", Description = "Create sample json file at path")]
        private bool Create { get; init; }

        [Option("-p", "--password", Description = "Current password, when the email changes")]
        private string? CurrentPassword { get; init; }

        [Option(
            "-s",
            "--second-factor",
            Description = "TOTP or recovery code, when the email changes and a second factor is on"
        )]
        private string? SecondFactorCode { get; init; }

        protected override async Task ExecuteAsync()
        {
            if (Create)
            {
                SampleJsonFileHelper.CreateSampleMultipleRequestJson(
                    RequestJsonFile,
                    new UpdateUserRequest(Guid.Empty, "username", "email@example.com")
                );
            }
            else
            {
                if (!FileExists(RequestJsonFile))
                    return;

                await ModifyUserAsync();
            }
        }

        private async Task ModifyUserAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var requests = SampleJsonFileHelper.ReadMultipleRequestJson<UpdateUserRequest>(
                RequestJsonFile
            );
            if (requests == null)
                return;

            foreach (var request in requests)
            {
                var result = await modificationService.ModifyUserAsync(
                    request with
                    {
                        Proof = new AccountKeyProof(CurrentPassword, SecondFactorCode),
                    }
                );
                Console.WriteLine(JsonSerializer.Serialize(result));
            }
        }
    }
}
