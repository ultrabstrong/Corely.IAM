namespace Corely.IAM.Security.Entities;

internal class IssuerAsymmetricKeyEntity : AsymmetricKeyEntity
{
    public Guid Id { get; set; }
    public DateTime? CompromisedUtc { get; set; }
}
