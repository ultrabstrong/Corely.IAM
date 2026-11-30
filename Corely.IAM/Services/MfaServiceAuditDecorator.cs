using Corely.Common.Extensions;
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

    private readonly IMfaService _inner = inner.ThrowIfNull(nameof(inner));
    private readonly IAuditProvider _auditProvider = auditProvider.ThrowIfNull(
        nameof(auditProvider)
    );

    public Task<EnableTotpResult> EnableTotpAsync(EnableTotpRequest request) =>
        _auditProvider.RecordAsync(
            OnUser(AuthAction.Create),
            () => _inner.EnableTotpAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ConfirmTotpResult> ConfirmTotpAsync(ConfirmTotpRequest request) =>
        _auditProvider.RecordAsync(
            OnUser(AuthAction.Update),
            () => _inner.ConfirmTotpAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<DisableTotpResult> DisableTotpAsync(DisableTotpRequest request) =>
        _auditProvider.RecordAsync(
            OnUser(AuthAction.Delete),
            () => _inner.DisableTotpAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<RegenerateRecoveryCodesResult> RegenerateRecoveryCodesAsync(
        RegenerateRecoveryCodesRequest request
    ) =>
        _auditProvider.RecordAsync(
            OnUser(AuthAction.Update),
            () => _inner.RegenerateRecoveryCodesAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<SecondFactorStatusResult> GetSecondFactorStatusAsync() =>
        _auditProvider.RecordAsync(
            OnUser(AuthAction.Read),
            () => _inner.GetSecondFactorStatusAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<ModifyResult> ModifyPreferredSecondFactorAsync(
        UpdatePreferredSecondFactorRequest request
    ) =>
        _auditProvider.RecordAsync(
            OnUser(AuthAction.Update),
            () => _inner.ModifyPreferredSecondFactorAsync(request),
            r => AuditOutcome.Of(r.ResultCode)
        );

    public Task<StartPasskeyVerificationResult> StartPasskeyReauthenticationAsync() =>
        _auditProvider.RecordAsync(
            OnUser(AuthAction.Read),
            () => _inner.StartPasskeyReauthenticationAsync(),
            r => AuditOutcome.Of(r.ResultCode)
        );

    private static AuditCall OnUser(AuthAction action) =>
        new(SERVICE, action, User.RESOURCE_TYPE) { AccountId = Guid.Empty };
}
