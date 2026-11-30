using Corely.DataAccess;
using Corely.DataAccess.EntityFramework.Configurations;
using Corely.IAM.Users.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Corely.IAM.Passkeys.Entities;

internal sealed class PasskeyChallengeEntityConfiguration
    : EntityConfigurationBase<PasskeyChallengeEntity>
{
    public PasskeyChallengeEntityConfiguration(IDbTypes dbTypes)
        : base(dbTypes) { }

    protected override void ConfigureInternal(EntityTypeBuilder<PasskeyChallengeEntity> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Purpose).IsRequired();
        builder
            .Property(e => e.Challenge)
            .IsRequired()
            .IsUnicode(false)
            .HasMaxLength(PasskeyChallengeEntity.CHALLENGE_MAX_LENGTH);
        builder.HasIndex(e => e.Challenge).IsUnique();

        builder.Property(e => e.MfaChallengeId).IsRequired(false);
        builder.Property(e => e.UsedUtc).IsRequired(false);
        builder.HasIndex(e => e.ExpiresUtc);

        builder
            .HasOne<UserEntity>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
