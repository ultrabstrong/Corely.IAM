using Corely.IAM.Models;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Users.Enums;

namespace Corely.IAM.Security.Providers;

internal interface ISecondFactorProvider
{
    Task<SecondFactors> GetSecondFactorsAsync(Guid userId);
    Task<bool> VerifyCodeAsync(Guid userId, string code);
    Task<bool> VerifyPasskeyAsync(
        Guid userId,
        PasskeyAssertion assertion,
        PasskeyChallengePurpose purpose,
        Guid? mfaChallengeId = null
    );
    Task SetPreferredSecondFactorAsync(Guid userId, SecondFactor? preferred);
    Task<string[]?> IssueRecoveryCodesIfFirstAsync(Guid userId, SecondFactors before);
    Task SettleAfterRemovalAsync(Guid userId);
}
