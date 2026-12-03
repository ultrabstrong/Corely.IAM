using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Invitations.Models;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Invitation;

internal partial class Invitation : CommandBase
{
    internal class CreateInvitation(
        IInvitationService invitationService,
        IAuthenticationService authenticationService
    ) : CommandBase("create", "Create a new invitation")
    {
        [Option("-a", "--account-id", Description = "Account ID (GUID)")]
        private string AccountId { get; init; } = null!;

        [Option("-e", "--email", Description = "Email address for the invitation")]
        private string Email { get; init; } = null!;

        [Option("-d", "--description", Description = "Optional description")]
        private string? InvitationDescription { get; init; }

        [Option("-x", "--expires", Description = "Expiration in seconds")]
        private int ExpiresInSeconds { get; init; } =
            CreateInvitationRequest.DEFAULT_EXPIRY_SECONDS;

        protected override async Task ExecuteAsync()
        {
            if (string.IsNullOrWhiteSpace(AccountId))
            {
                ShowHelp("--account-id is required");
                return;
            }

            if (string.IsNullOrWhiteSpace(Email))
            {
                ShowHelp("--email is required");
                return;
            }

            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var request = new CreateInvitationRequest(
                Guid.Parse(AccountId),
                Email,
                InvitationDescription,
                ExpiresInSeconds
            );

            var result = await invitationService.CreateInvitationAsync(request);

            if (result.ResultCode == CreateInvitationResultCode.Success)
            {
                Success($"Invitation created successfully");
                Info($"  Invitation ID: {result.InvitationId}");
                Info($"  Token: {result.Token}");
            }
            else
            {
                Error($"{result.ResultCode}: {result.Message}");
            }
        }
    }
}
