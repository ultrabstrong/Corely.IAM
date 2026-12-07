using Corely.DataAccess;
using Corely.DataAccess.EntityFramework.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Corely.IAM.TotpAuths.Entities;

internal sealed class TotpAuthEntityConfiguration : EntityConfigurationBase<TotpAuthEntity>
{
    public TotpAuthEntityConfiguration(IDbTypes dbTypes)
        : base(dbTypes) { }

    protected override void ConfigureInternal(EntityTypeBuilder<TotpAuthEntity> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.HasIndex(e => e.UserId).IsUnique();

        builder
            .Property(e => e.EncryptedSecret)
            .IsRequired()
            .HasMaxLength(TotpAuthEntity.ENCRYPTED_SECRET_MAX_LENGTH);

        builder.Property(e => e.IsEnabled).IsRequired().HasDefaultValue(false);
        builder.Property(e => e.LastUsedTimeStep).IsRequired(false);
        builder.Property(e => e.FailedCodesSinceLastSuccess).IsRequired().HasDefaultValue(0);
        builder.Property(e => e.LockedUtc).IsRequired(false);
    }
}
