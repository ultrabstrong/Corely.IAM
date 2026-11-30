using Corely.IAM.Security.Models;

namespace Corely.IAM.Security.Providers;

internal interface IReauthenticationProvider
{
    Task<ReauthenticationResult> VerifyCurrentPasswordAsync(Guid userId, string? currentPassword);
    Task<ReauthenticationResult> VerifySecondFactorAsync(Guid userId, SecondFactorProof proof);
    Task<ReauthenticationResult> VerifyAccountKeyProofAsync(Guid userId, AccountKeyProof proof);
    Task<ReauthenticationResult> VerifyIdentityAsync(Guid userId, string? currentPassword);
}
