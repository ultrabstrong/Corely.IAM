using Corely.Common.Filtering;
using Corely.Common.Filtering.Ordering;
using Corely.IAM.Extensions;
using Corely.IAM.Invitations.Models;
using Corely.IAM.Models;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Invitations.Processors;

internal class InvitationProcessorTelemetryDecorator(
    IInvitationProcessor inner,
    ILogger<InvitationProcessorTelemetryDecorator> logger
) : IInvitationProcessor
{
    public async Task<CreateInvitationResult> CreateInvitationAsync(
        CreateInvitationRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(InvitationProcessor),
            request,
            () => inner.CreateInvitationAsync(request),
            logResult: false
        );

    public async Task<AcceptInvitationResult> AcceptInvitationAsync(
        AcceptInvitationRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(InvitationProcessor),
            request,
            () => inner.AcceptInvitationAsync(request),
            logResult: true
        );

    public async Task<RevokeInvitationResult> RevokeInvitationAsync(
        RevokeInvitationRequest request
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(InvitationProcessor),
            request,
            () => inner.RevokeInvitationAsync(request),
            logResult: true
        );

    public async Task<ListResult<Invitation>> ListInvitationsAsync(
        ListInvitationsRequest request,
        IReadOnlySet<Guid>? authorizedResourceIds = null
    ) =>
        await logger.ExecuteWithLoggingAsync(
            nameof(InvitationProcessor),
            request,
            () => inner.ListInvitationsAsync(request, authorizedResourceIds),
            logResult: true
        );
}
