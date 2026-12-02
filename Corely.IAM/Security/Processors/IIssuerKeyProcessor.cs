using Corely.IAM.Models;
using Corely.IAM.Security.Entities;
using Corely.IAM.Security.Models;

namespace Corely.IAM.Security.Processors;

internal interface IIssuerKeyProcessor
{
    Task<IssuerAsymmetricKeyEntity> GetSigningKeyAsync();
    Task<AccountJsonWebKeySet> GetJsonWebKeySetAsync();
    Task<ModifyResult> RotateAsync();
    Task<CompromiseAccountKeyResult> MarkCompromisedAsync(int version);
}
