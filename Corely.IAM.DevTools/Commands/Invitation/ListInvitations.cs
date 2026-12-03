using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Invitations.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Invitation;

internal partial class Invitation : CommandBase
{
    internal class ListInvitations(
        IInvitationService invitationService,
        IAuthenticationService authenticationService
    ) : CommandBase("list", "List invitations for an account")
    {
        private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

        [Option("-a", "--account-id", Description = "Account ID (GUID)")]
        private string AccountId { get; init; } = null!;

        [Option("-s", "--skip", Description = "Number of records to skip")]
        private int Skip { get; init; } = 0;

        [Option("-t", "--take", Description = "Number of records to take")]
        private int Take { get; init; } = 20;

        protected override async Task ExecuteAsync()
        {
            if (string.IsNullOrWhiteSpace(AccountId))
            {
                ShowHelp("--account-id is required");
                return;
            }

            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var result = await invitationService.ListInvitationsAsync(
                new ListInvitationsRequest(Guid.Parse(AccountId), Skip: Skip, Take: Take)
            );

            Console.WriteLine(JsonSerializer.Serialize(result, _jsonOptions));
        }
    }
}
