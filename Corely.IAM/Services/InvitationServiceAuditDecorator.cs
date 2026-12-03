using Corely.IAM.Accounts.Models;
using Corely.IAM.Audits.Models;
using Corely.IAM.Audits.Providers;
using Corely.IAM.Invitations.Models;
using Corely.IAM.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Security.Enums;

namespace Corely.IAM.Services;

internal class InvitationServiceAuditDecorator(
    IInvitationService inner,
    IAuditProvider auditProvider
) : IInvitationService
{
    private const string SERVICE = nameof(IInvitationService);

    public Task<CreateInvitationResult> CreateInvitationAsync(CreateInvitationRequest request) =>
        auditProvider.RecordAsync(
            OnAccount(AuthAction.Update, request.AccountId),
            () => inner.CreateInvitationAsync(request),
            r => AuditOutcome.Of(r.ResultCode, r.InvitationId)
        );

    public Task<AcceptInvitationResult> AcceptInvitationAsync(AcceptInvitationRequest request) =>
        auditProvider.RecordAsync(
            new AuditCall(SERVICE, AuthAction.Update, Account.RESOURCE_TYPE)
            {
                AccountId = Guid.Empty,
            },
            () => inner.AcceptInvitationAsync(request),
            r => AuditOutcome.Of(r.ResultCode, r.AccountId) with { AccountId = r.AccountId }
        );

    public Task<RevokeInvitationResult> RevokeInvitationAsync(RevokeInvitationRequest request) =>
        auditProvider.RecordAsync(
            OnAccount(AuthAction.Update, request.AccountId) with
            {
                ResourceIds = [request.AccountId, request.InvitationId],
            },
            () => inner.RevokeInvitationAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RetrieveListResult<Invitation>> ListInvitationsAsync(
        ListInvitationsRequest request
    ) =>
        auditProvider.RecordAsync(
            OnAccount(AuthAction.Read, request.AccountId),
            () => inner.ListInvitationsAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    private static AuditCall OnAccount(AuthAction action, Guid accountId) =>
        new(SERVICE, action, Account.RESOURCE_TYPE)
        {
            AccountId = accountId,
            ResourceIds = [accountId],
        };
}
