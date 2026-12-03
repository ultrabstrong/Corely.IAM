using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Groups.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Modification;

internal partial class Modification : CommandBase
{
    internal class ModifyGroup(
        IModificationService modificationService,
        IAuthenticationService authenticationService
    ) : CommandBase("group", "Update a group")
    {
        [Argument("Filepath to update group request json", true)]
        private string RequestJsonFile { get; init; } = null!;

        [Option("-c", "--create", Description = "Create sample json file at path")]
        private bool Create { get; init; }

        protected override async Task ExecuteAsync()
        {
            if (Create)
            {
                SampleJsonFileHelper.CreateSampleMultipleRequestJson(
                    RequestJsonFile,
                    new UpdateGroupRequest(Guid.Empty, Guid.Empty, "groupName", "description")
                );
            }
            else
            {
                if (!FileExists(RequestJsonFile))
                    return;

                await ModifyGroupAsync();
            }
        }

        private async Task ModifyGroupAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var requests = SampleJsonFileHelper.ReadMultipleRequestJson<UpdateGroupRequest>(
                RequestJsonFile
            );
            if (requests == null)
                return;

            foreach (var request in requests)
            {
                var result = await modificationService.ModifyGroupAsync(request);
                Console.WriteLine(JsonSerializer.Serialize(result));
            }
        }
    }
}
