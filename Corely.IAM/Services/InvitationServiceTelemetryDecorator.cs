using Corely.IAM.Extensions;
using Corely.IAM.Invitations.Models;
using Corely.IAM.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Services;

internal class InvitationServiceTelemetryDecorator(
    IInvitationService inner,
    ILogger<InvitationServiceTelemetryDecorator> logger
) : IInvitationService
{
    public async Task<CreateInvitationResult> CreateInvitationAsync(
        CreateInvitationRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(InvitationService),
            request,
            () => inner.CreateInvitationAsync(request),
            logResult: false
        );

    public async Task<AcceptInvitationResult> AcceptInvitationAsync(
        AcceptInvitationRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(InvitationService),
            request,
            () => inner.AcceptInvitationAsync(request),
            logResult: true
        );

    public async Task<RevokeInvitationResult> RevokeInvitationAsync(
        RevokeInvitationRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(InvitationService),
            request,
            () => inner.RevokeInvitationAsync(request),
            logResult: true
        );

    public async Task<RetrieveListResult<Invitation>> ListInvitationsAsync(
        ListInvitationsRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(InvitationService),
            request,
            () => inner.ListInvitationsAsync(request),
            logResult: true
        );
}
