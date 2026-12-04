using Corely.DataAccess;
using Corely.DataAccess.EntityFramework.Configurations;
using Corely.IAM.Accounts.Models;
using Corely.IAM.DataAccess;
using Corely.IAM.Invitations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Corely.IAM.Accounts.Entities;

internal sealed class AccountEntityConfiguration : EntityConfigurationBase<AccountEntity>
{
    public AccountEntityConfiguration(IDbTypes dbTypes)
        : base(dbTypes) { }

    protected override void ConfigureInternal(EntityTypeBuilder<AccountEntity> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder
            .Property(e => e.AccountName)
            .IsRequired()
            .HasMaxLength(Account.ACCOUNT_NAME_MAX_LENGTH)
            .ComparedIgnoringCase(DbTypes);

        builder.HasIndex(e => e.AccountName).IsUnique();

        builder
            .HasMany(e => e.Groups)
            .WithOne(e => e.Account)
            .HasForeignKey(p => p.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(e => e.Roles)
            .WithOne(e => e.Account)
            .HasForeignKey(p => p.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(e => e.Permissions)
            .WithOne(e => e.Account)
            .HasForeignKey(p => p.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(e => e.Invitations)
            .WithOne(e => e.Account)
            .HasForeignKey(p => p.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(e => e.SymmetricKeys)
            .WithOne()
            .HasForeignKey(p => p.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(e => e.AsymmetricKeys)
            .WithOne()
            .HasForeignKey(p => p.AccountId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
