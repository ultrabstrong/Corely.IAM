using Corely.DataAccess;
using Corely.DataAccess.EntityFramework.Configurations;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Corely.IAM.Security.Entities;

internal class IssuerAsymmetricKeyEntityConfiguration
    : EntityConfigurationBase<IssuerAsymmetricKeyEntity>
{
    public IssuerAsymmetricKeyEntityConfiguration(IDbTypes dbTypes)
        : base(dbTypes) { }

    protected override void ConfigureInternal(EntityTypeBuilder<IssuerAsymmetricKeyEntity> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.HasIndex(e => new { e.KeyUsedFor, e.Version }).IsUnique();

        builder.Property(e => e.KeyUsedFor).HasConversion<string>();

        builder.Property(e => e.ProviderName).IsRequired();

        builder.Property(e => e.Version).IsRequired();

        builder.Property(e => e.PublicKey).IsRequired();

        builder.Property(e => e.EncryptedPrivateKey).IsRequired();
    }
}
