using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Groups.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Retrieval;

internal partial class Retrieval : CommandBase
{
    internal class ListGroups(
        IRetrievalService retrievalService,
        IAuthenticationService authenticationService
    ) : CommandBase("list-groups", "List groups")
    {
        private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

        [Option("-a", "--account-id", Description = "Account ID (GUID)")]
        private string AccountId { get; init; } = null!;

        [Option("-s", "--skip", Description = "Number of records to skip")]
        private int Skip { get; init; } = 0;

        [Option("-t", "--take", Description = "Number of records to take")]
        private int Take { get; init; } = 25;

        protected override async Task ExecuteAsync()
        {
            if (string.IsNullOrWhiteSpace(AccountId))
            {
                ShowHelp("--account-id is required");
                return;
            }

            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var result = await retrievalService.ListGroupsAsync(
                new ListGroupsRequest(Guid.Parse(AccountId), Skip: Skip, Take: Take)
            );
            Console.WriteLine(JsonSerializer.Serialize(result, _jsonOptions));
        }
    }
}
