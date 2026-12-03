using System.Text.Json;
using Corely.IAM.Accounts.Models;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Retrieval;

internal partial class Retrieval : CommandBase
{
    internal class ListAccounts(
        IRetrievalService retrievalService,
        IAuthenticationService authenticationService
    ) : CommandBase("list-accounts", "List accounts")
    {
        private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

        [Option("-s", "--skip", Description = "Number of records to skip")]
        private int Skip { get; init; } = 0;

        [Option("-t", "--take", Description = "Number of records to take")]
        private int Take { get; init; } = 25;

        protected override async Task ExecuteAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var result = await retrievalService.ListAccountsAsync(
                new ListAccountsRequest(Skip: Skip, Take: Take)
            );
            Console.WriteLine(JsonSerializer.Serialize(result, _jsonOptions));
        }
    }
}
