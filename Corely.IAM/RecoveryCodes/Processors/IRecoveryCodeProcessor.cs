namespace Corely.IAM.RecoveryCodes.Processors;

internal interface IRecoveryCodeProcessor
{
    Task<string[]> IssueRecoveryCodesAsync(Guid userId);
    Task<bool> VerifyRecoveryCodeAsync(Guid userId, string code);
    Task<int> CountRemainingRecoveryCodesAsync(Guid userId);
    Task DeleteRecoveryCodesAsync(Guid userId);
}
