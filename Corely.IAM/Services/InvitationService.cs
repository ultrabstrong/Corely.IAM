using Corely.IAM.Invitations.Models;
using Corely.IAM.Invitations.Processors;
using Corely.IAM.Models;

namespace Corely.IAM.Services;

internal class InvitationService(IInvitationProcessor invitationProcessor) : IInvitationService
{
    public Task<CreateInvitationResult> CreateInvitationAsync(CreateInvitationRequest request) =>
        invitationProcessor.CreateInvitationAsync(request);

    public Task<AcceptInvitationResult> AcceptInvitationAsync(AcceptInvitationRequest request) =>
        invitationProcessor.AcceptInvitationAsync(request);

    public Task<RevokeInvitationResult> RevokeInvitationAsync(RevokeInvitationRequest request) =>
        invitationProcessor.RevokeInvitationAsync(request);

    public async Task<RetrieveListResult<Invitation>> ListInvitationsAsync(
        ListInvitationsRequest request
    )
    {
        var result = await invitationProcessor.ListInvitationsAsync(request);
        return new RetrieveListResult<Invitation>(result.ResultCode, result.Message, result.Data);
    }
}
