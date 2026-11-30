using Corely.IAM.Models;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models;

namespace Corely.IAM.Passkeys.Processors;

internal interface IPasskeyProcessor
{
    Task<StartPasskeyRegistrationResult> StartPasskeyRegistrationAsync(Guid userId);
    Task<RegisterPasskeyResult> RegisterPasskeyAsync(Guid userId, RegisterPasskeyRequest request);
    Task<RetrieveSingleResult<List<Passkey>>> ListPasskeysAsync(Guid userId);
    Task<ModifyResult> ModifyPasskeyAsync(Guid userId, UpdatePasskeyRequest request);
    Task<DeregisterPasskeyResult> DeregisterPasskeyAsync(Guid userId, Guid passkeyId);
    Task<StartPasskeyVerificationResult> StartPasskeyVerificationAsync(
        Guid userId,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId
    );
    Task<bool> VerifyPasskeyAsync(
        Guid userId,
        PasskeyAssertion assertion,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId
    );
    Task<int> CountPasskeysAsync(Guid userId);
    Task<int> CountPasskeyOnlyUsersAsync();
}
