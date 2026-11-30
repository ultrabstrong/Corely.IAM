using Corely.DataAccess;
using Corely.DataAccess.EntityFramework.Configurations;
using Corely.IAM.Users.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Corely.IAM.RecoveryCodes.Entities;

internal sealed class RecoveryCodeEntityConfiguration : EntityConfigurationBase<RecoveryCodeEntity>
{
    public RecoveryCodeEntityConfiguration(IDbTypes dbTypes)
        : base(dbTypes) { }

    protected override void ConfigureInternal(EntityTypeBuilder<RecoveryCodeEntity> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder
            .Property(e => e.CodeHash)
            .IsRequired()
            .HasMaxLength(RecoveryCodeEntity.CODE_HASH_MAX_LENGTH);

        builder.Property(e => e.UsedUtc).IsRequired(false);

        builder.HasIndex(e => e.UserId);

        builder
            .HasOne<UserEntity>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
