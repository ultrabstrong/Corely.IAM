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

    public async Task<StartPasskeyRegistrationResult> StartPasskeyRegistrationAsync(Guid userId) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await inner.StartPasskeyRegistrationAsync(userId)
            : new(StartPasskeyRegistrationResultCode.UnauthorizedError, UNAUTHORIZED, null);

    public async Task<RegisterPasskeyResult> RegisterPasskeyAsync(
        Guid userId,
        RegisterPasskeyRequest request
    ) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await inner.RegisterPasskeyAsync(userId, request)
            : new(RegisterPasskeyResultCode.UnauthorizedError, UNAUTHORIZED, Guid.Empty, null);

    public async Task<RetrieveSingleResult<List<Passkey>>> ListPasskeysAsync(Guid userId) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await inner.ListPasskeysAsync(userId)
            : new(RetrieveResultCode.UnauthorizedError, UNAUTHORIZED, null, null);

    public async Task<ModifyResult> ModifyPasskeyAsync(Guid userId, UpdatePasskeyRequest request) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await inner.ModifyPasskeyAsync(userId, request)
            : new(ModifyResultCode.UnauthorizedError, UNAUTHORIZED);

    public async Task<DeregisterPasskeyResult> DeregisterPasskeyAsync(
        Guid userId,
        Guid passkeyId
    ) =>
        authorizationProvider.IsAuthorizedForOwnUser(userId)
            ? await inner.DeregisterPasskeyAsync(userId, passkeyId)
            : new(DeregisterPasskeyResultCode.UnauthorizedError, UNAUTHORIZED);

    public Task<StartPasskeyVerificationResult> StartPasskeyVerificationAsync(
        Guid userId,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId
    ) => inner.StartPasskeyVerificationAsync(userId, purpose, mfaChallengeId);

    public Task<bool> VerifyPasskeyAsync(
        Guid userId,
        PasskeyAssertion assertion,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId
    ) => inner.VerifyPasskeyAsync(userId, assertion, purpose, mfaChallengeId);

    public Task<int> CountPasskeysAsync(Guid userId) => inner.CountPasskeysAsync(userId);

    public Task<int> CountPasskeyOnlyUsersAsync() => inner.CountPasskeyOnlyUsersAsync();
}
