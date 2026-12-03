using Corely.IAM.Audits.Models;
using Corely.IAM.Audits.Providers;
using Corely.IAM.PasswordRecoveries.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Services;

internal class PasswordRecoveryServiceAuditDecorator(
    IPasswordRecoveryService inner,
    IAuditProvider auditProvider
) : IPasswordRecoveryService
{
    private const string SERVICE = nameof(IPasswordRecoveryService);

    public Task<RequestPasswordRecoveryResult> RequestPasswordRecoveryAsync(
        RequestPasswordRecoveryRequest request
    ) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Execute),
            () => inner.RequestPasswordRecoveryAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ValidatePasswordRecoveryTokenResult> ValidatePasswordRecoveryTokenAsync(
        ValidatePasswordRecoveryTokenRequest request
    ) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Read),
            () => inner.ValidatePasswordRecoveryTokenAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ResetPasswordWithRecoveryResult> ResetPasswordWithRecoveryAsync(
        ResetPasswordWithRecoveryRequest request
    ) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Update),
            () => inner.ResetPasswordWithRecoveryAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    private static AuditCall OnUser(AuthAction action) =>
        new(SERVICE, action, User.RESOURCE_TYPE) { AccountId = Guid.Empty };
}
