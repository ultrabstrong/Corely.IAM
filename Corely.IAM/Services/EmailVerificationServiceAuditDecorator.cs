using Corely.IAM.Audits.Models;
using Corely.IAM.Audits.Providers;
using Corely.IAM.EmailVerifications.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Services;

internal class EmailVerificationServiceAuditDecorator(
    IEmailVerificationService inner,
    IAuditProvider auditProvider
) : IEmailVerificationService
{
    private const string SERVICE = nameof(IEmailVerificationService);

    public Task<RequestEmailVerificationResult> RequestEmailVerificationAsync() =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Execute),
            () => inner.RequestEmailVerificationAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RequestEmailVerificationResult> RequestEmailVerificationForUserAsync(Guid userId) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Execute),
            () => inner.RequestEmailVerificationForUserAsync(userId),
            r => AuditOutcome.Of(r.ResultCode, userId)
        );

    public Task<RequestEmailVerificationResult> ResendEmailVerificationAsync(
        string challengeToken
    ) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Execute),
            () => inner.ResendEmailVerificationAsync(challengeToken),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<GetEmailVerificationStatusResult> GetEmailVerificationStatusAsync(
        string challengeToken
    ) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Read),
            () => inner.GetEmailVerificationStatusAsync(challengeToken),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RejectEmailVerificationResult> RejectEmailVerificationAsync(
        VerifyEmailRequest request
    ) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Delete),
            () => inner.RejectEmailVerificationAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<VerifyEmailResult> VerifyEmailAsync(VerifyEmailRequest request) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Update),
            () => inner.VerifyEmailAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    private static AuditCall OnUser(AuthAction action) =>
        new(SERVICE, action, User.RESOURCE_TYPE) { AccountId = Guid.Empty };
}
