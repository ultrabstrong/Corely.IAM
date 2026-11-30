using Corely.Common.Extensions;
using Corely.IAM.Models;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Security.Providers;

namespace Corely.IAM.Passkeys.Processors;

internal class PasskeyProcessorAuthorizationDecorator(
    IPasskeyProcessor inner,
    IAuthorizationProvider authorizationProvider
) : IPasskeyProcessor
{
    private const string UNAUTHORIZED = "Unauthorized";

    private readonly IPasskeyProcessor _inner = inner.ThrowIfNull(nameof(inner));
    private readonly IAuthorizationProvider _authorizationProvider =
        authorizationProvider.ThrowIfNull(nameof(authorizationProvider));

    public async Task<StartPasskeyRegistrationResult> StartPasskeyRegistrationAsync(Guid userId) =>
        _authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await _inner.StartPasskeyRegistrationAsync(userId)
            : new(StartPasskeyRegistrationResultCode.UnauthorizedError, UNAUTHORIZED, null);

    public async Task<RegisterPasskeyResult> RegisterPasskeyAsync(
        Guid userId,
        RegisterPasskeyRequest request
    ) =>
        _authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await _inner.RegisterPasskeyAsync(userId, request)
            : new(RegisterPasskeyResultCode.UnauthorizedError, UNAUTHORIZED, Guid.Empty, null);

    public async Task<RetrieveSingleResult<List<Passkey>>> ListPasskeysAsync(Guid userId) =>
        _authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await _inner.ListPasskeysAsync(userId)
            : new(RetrieveResultCode.UnauthorizedError, UNAUTHORIZED, null, null);

    public async Task<ModifyResult> ModifyPasskeyAsync(Guid userId, UpdatePasskeyRequest request) =>
        _authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await _inner.ModifyPasskeyAsync(userId, request)
            : new(ModifyResultCode.UnauthorizedError, UNAUTHORIZED);

    public async Task<DeregisterPasskeyResult> DeregisterPasskeyAsync(
        Guid userId,
        Guid passkeyId
    ) =>
        _authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await _inner.DeregisterPasskeyAsync(userId, passkeyId)
            : new(DeregisterPasskeyResultCode.UnauthorizedError, UNAUTHORIZED);

    public Task<StartPasskeyVerificationResult> StartPasskeyVerificationAsync(
        Guid userId,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId
    ) => _inner.StartPasskeyVerificationAsync(userId, purpose, mfaChallengeId);

    public Task<bool> VerifyPasskeyAsync(
        Guid userId,
        PasskeyAssertion assertion,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId
    ) => _inner.VerifyPasskeyAsync(userId, assertion, purpose, mfaChallengeId);

    public Task<int> CountPasskeysAsync(Guid userId) => _inner.CountPasskeysAsync(userId);

    public Task<int> CountPasskeyOnlyUsersAsync() => _inner.CountPasskeyOnlyUsersAsync();
}
