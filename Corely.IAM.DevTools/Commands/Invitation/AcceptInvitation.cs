using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Invitations.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Invitation;

internal partial class Invitation : CommandBase
{
    internal class AcceptInvitation(
        IInvitationService invitationService,
        IAuthenticationService authenticationService
    ) : CommandBase("accept", "Accept an invitation")
    {
        [Option("-t", "--token", Description = "Invitation token")]
        private string Token { get; init; } = null!;

        protected override async Task ExecuteAsync()
        {
            if (string.IsNullOrWhiteSpace(Token))
            {
                ShowHelp("--token is required");
                return;
            }

            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var request = new AcceptInvitationRequest(Token);
            var result = await invitationService.AcceptInvitationAsync(request);

            if (result.ResultCode == AcceptInvitationResultCode.Success)
            {
                Success($"Invitation accepted successfully");
                Info($"  Account ID: {result.AccountId}");
            }
            else
            {
                Error($"{result.ResultCode}: {result.Message}");
            }
        }
    }
}
