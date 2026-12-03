using Corely.IAM.Audits.Models;
using Corely.IAM.Audits.Providers;
using Corely.IAM.Models;
using Corely.IAM.RecoveryCodes.Models;
using Corely.IAM.Security.Enums;
using Corely.IAM.TotpAuths.Models;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Services;

internal class MfaServiceAuditDecorator(IMfaService inner, IAuditProvider auditProvider)
    : IMfaService
{
    private const string SERVICE = nameof(IMfaService);

    public Task<EnableTotpResult> EnableTotpAsync(EnableTotpRequest request) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Create),
            () => inner.EnableTotpAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ConfirmTotpResult> ConfirmTotpAsync(ConfirmTotpRequest request) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Update),
            () => inner.ConfirmTotpAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DisableTotpResult> DisableTotpAsync(DisableTotpRequest request) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Delete),
            () => inner.DisableTotpAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RegenerateRecoveryCodesResult> RegenerateRecoveryCodesAsync(
        RegenerateRecoveryCodesRequest request
    ) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Update),
            () => inner.RegenerateRecoveryCodesAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<SecondFactorStatusResult> GetSecondFactorStatusAsync() =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Read),
            () => inner.GetSecondFactorStatusAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> ModifyPreferredSecondFactorAsync(
        UpdatePreferredSecondFactorRequest request
    ) =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Update),
            () => inner.ModifyPreferredSecondFactorAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<StartPasskeyVerificationResult> StartPasskeyReauthenticationAsync() =>
        auditProvider.RecordAsync(
            OnUser(AuthAction.Read),
            () => inner.StartPasskeyReauthenticationAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    private static AuditCall OnUser(AuthAction action) =>
        new(SERVICE, action, User.RESOURCE_TYPE) { AccountId = Guid.Empty };
}
