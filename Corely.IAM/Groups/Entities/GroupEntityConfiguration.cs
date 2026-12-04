using Corely.DataAccess;
using Corely.DataAccess.EntityFramework.Configurations;
using Corely.DataAccess.Extensions;
using Corely.IAM.DataAccess;
using Corely.IAM.Entities;
using Corely.IAM.Groups.Models;
using Corely.IAM.Roles.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Corely.IAM.Groups.Entities;

internal sealed class GroupEntityConfiguration : EntityConfigurationBase<GroupEntity>
{
    public GroupEntityConfiguration(IDbTypes dbTypes)
        : base(dbTypes) { }

    protected override void ConfigureInternal(EntityTypeBuilder<GroupEntity> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder
            .Property(e => e.Name)
            .IsRequired()
            .HasMaxLength(Group.NAME_MAX_LENGTH)
            .ComparedIgnoringCase(DbTypes);

        builder.HasIndex(e => new { e.AccountId, e.Name }).IsUnique();

        builder
            .HasMany(e => e.Roles)
            .WithMany(e => e.Groups)
            .UsingEntity<GroupRole>(
                j =>
                    j.HasOne<RoleEntity>()
                        .WithMany()
                        .HasForeignKey(e => e.RolesId)
                        .OnDelete(DeleteBehavior.NoAction),
                j =>
                    j.HasOne<GroupEntity>()
                        .WithMany()
                        .HasForeignKey(e => e.GroupsId)
                        .OnDelete(DeleteBehavior.NoAction),
                j => j.ConfigureTable()
            );
    }
}
