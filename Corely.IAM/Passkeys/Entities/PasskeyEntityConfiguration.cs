using Corely.DataAccess;
using Corely.DataAccess.EntityFramework.Configurations;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Users.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Corely.IAM.Passkeys.Entities;

internal sealed class PasskeyEntityConfiguration : EntityConfigurationBase<PasskeyEntity>
{
    public PasskeyEntityConfiguration(IDbTypes dbTypes)
        : base(dbTypes) { }

    protected override void ConfigureInternal(EntityTypeBuilder<PasskeyEntity> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder
            .Property(e => e.CredentialId)
            .IsRequired()
            .IsUnicode(false)
            .HasMaxLength(PasskeyEntity.CREDENTIAL_ID_MAX_LENGTH);
        builder.HasIndex(e => e.CredentialId).IsUnique();

        builder
            .Property(e => e.PublicKey)
            .IsRequired()
            .IsUnicode(false)
            .HasMaxLength(PasskeyEntity.PUBLIC_KEY_MAX_LENGTH);
        builder.Property(e => e.Algorithm).IsRequired();
        builder.Property(e => e.SignCount).IsRequired();
        builder.Property(e => e.Name).IsRequired().HasMaxLength(Passkey.NAME_MAX_LENGTH);
        builder.Property(e => e.IsUserVerified).IsRequired();
        builder
            .Property(e => e.Transports)
            .IsRequired()
            .IsUnicode(false)
            .HasMaxLength(PasskeyEntity.TRANSPORTS_MAX_LENGTH);
        builder.Property(e => e.LastUsedUtc).IsRequired(false);

        builder.HasIndex(e => e.UserId);

        builder
            .HasOne<UserEntity>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
