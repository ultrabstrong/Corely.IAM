using System.Text.Json;
using Corely.IAM.Accounts.Models;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Modification;

internal partial class Modification : CommandBase
{
    internal class ModifyAccount(
        IModificationService modificationService,
        IAuthenticationService authenticationService
    ) : CommandBase("account", "Update an account")
    {
        [Argument("Filepath to update account request json", true)]
        private string RequestJsonFile { get; init; } = null!;

        [Option("-c", "--create", Description = "Create sample json file at path")]
        private bool Create { get; init; }

        protected override async Task ExecuteAsync()
        {
            if (Create)
            {
                SampleJsonFileHelper.CreateSampleMultipleRequestJson(
                    RequestJsonFile,
                    new UpdateAccountRequest(Guid.Empty, "accountName")
                );
            }
            else
            {
                if (!FileExists(RequestJsonFile))
                    return;

                await ModifyAccountAsync();
            }
        }

        private async Task ModifyAccountAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var requests = SampleJsonFileHelper.ReadMultipleRequestJson<UpdateAccountRequest>(
                RequestJsonFile
            );
            if (requests == null)
                return;

            foreach (var request in requests)
            {
                var result = await modificationService.ModifyAccountAsync(request);
                Console.WriteLine(JsonSerializer.Serialize(result));
            }
        }
    }
}
