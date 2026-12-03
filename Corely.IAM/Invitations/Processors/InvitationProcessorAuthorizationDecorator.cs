using Corely.Common.Filtering;
using Corely.Common.Filtering.Ordering;
using Corely.IAM.Accounts.Models;
using Corely.IAM.Invitations.Models;
using Corely.IAM.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.Invitations.Processors;

internal class InvitationProcessorAuthorizationDecorator(
    IInvitationProcessor inner,
    IAuthorizationProvider authorizationProvider
) : IInvitationProcessor
{
    public async Task<CreateInvitationResult> CreateInvitationAsync(
        CreateInvitationRequest request
    ) =>
        authorizationProvider.HasAccountContext(request.AccountId)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Update,
            Account.RESOURCE_TYPE,
            request.AccountId
        )
            ? await inner.CreateInvitationAsync(request)
            : new CreateInvitationResult(
                CreateInvitationResultCode.UnauthorizedError,
                $"Unauthorized to create invitation for account {request.AccountId}",
                null,
                null
            );

    public async Task<AcceptInvitationResult> AcceptInvitationAsync(
        AcceptInvitationRequest request
    ) =>
        authorizationProvider.IsNonSystemUserContext()
            ? await inner.AcceptInvitationAsync(request)
            : new AcceptInvitationResult(
                AcceptInvitationResultCode.UnauthorizedError,
                "Unauthorized to accept invitation",
                null
            );

    public async Task<RevokeInvitationResult> RevokeInvitationAsync(
        RevokeInvitationRequest request
    ) =>
        authorizationProvider.HasAccountContext(request.AccountId)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Update,
            Account.RESOURCE_TYPE,
            request.AccountId
        )
            ? await inner.RevokeInvitationAsync(request)
            : new RevokeInvitationResult(
                RevokeInvitationResultCode.UnauthorizedError,
                $"Unauthorized to revoke invitation for account {request.AccountId}"
            );

    public async Task<ListResult<Invitation>> ListInvitationsAsync(
        ListInvitationsRequest request,
        IReadOnlySet<Guid>? authorizedResourceIds = null
    ) =>
        authorizationProvider.HasAccountContext(request.AccountId)
        && await authorizationProvider.IsAuthorizedAsync(
            AuthAction.Read,
            Account.RESOURCE_TYPE,
            request.AccountId
        )
            ? await inner.ListInvitationsAsync(request, authorizedResourceIds)
            : new ListResult<Invitation>(
                RetrieveResultCode.UnauthorizedError,
                $"Unauthorized to list invitations for account {request.AccountId}",
                null
            );
}
