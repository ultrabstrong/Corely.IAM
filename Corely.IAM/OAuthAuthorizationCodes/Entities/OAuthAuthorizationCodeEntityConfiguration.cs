using Corely.DataAccess;
using Corely.DataAccess.EntityFramework.Configurations;
using Corely.IAM.Accounts.Entities;
using Corely.IAM.OAuthAuthorizationCodes.Models;
using Corely.IAM.Security.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Corely.IAM.OAuthAuthorizationCodes.Entities;

internal sealed class OAuthAuthorizationCodeEntityConfiguration
    : EntityConfigurationBase<OAuthAuthorizationCodeEntity>
{
    public OAuthAuthorizationCodeEntityConfiguration(IDbTypes dbTypes)
        : base(dbTypes) { }

    protected override void ConfigureInternal(
        EntityTypeBuilder<OAuthAuthorizationCodeEntity> builder
    )
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.UserId).IsRequired();
        builder.Property(e => e.AccountId).IsRequired();
        builder
            .Property(e => e.OAuthClientId)
            .IsRequired()
            .HasMaxLength(IssueOAuthAuthorizationCodeRequest.CLIENT_ID_MAX_LENGTH);
        builder
            .Property(e => e.RedirectUri)
            .IsRequired()
            .HasMaxLength(IssueOAuthAuthorizationCodeRequest.REDIRECT_URI_MAX_LENGTH);
        builder
            .Property(e => e.CodeHash)
            .IsRequired()
            .HasMaxLength(OAuthAuthorizationCodeEntity.CODE_HASH_MAX_LENGTH);
        builder
            .Property(e => e.CodeChallenge)
            .IsRequired()
            .HasMaxLength(IssueOAuthAuthorizationCodeRequest.CODE_CHALLENGE_LENGTH);
        builder
            .Property(e => e.Scope)
            .IsRequired()
            .HasMaxLength(IssueOAuthAuthorizationCodeRequest.SCOPE_MAX_LENGTH);
        builder
            .Property(e => e.Nonce)
            .IsRequired(false)
            .HasMaxLength(IssueOAuthAuthorizationCodeRequest.NONCE_MAX_LENGTH);
        builder
            .Property(e => e.Device)
            .IsRequired(false)
            .HasMaxLength(SessionDevice.STORED_MAX_LENGTH);
        builder.Property(e => e.AuthenticatedUtc).IsRequired();
        builder.Property(e => e.ExpiresUtc).IsRequired();
        builder.Property(e => e.RedeemedUtc).IsRequired(false);
        builder.Property(e => e.AuthTokenId).IsRequired(false);

        builder.HasIndex(e => e.UserId);
        builder.HasIndex(e => e.AccountId);
        builder.HasIndex(e => e.ExpiresUtc);

        builder
            .HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne<AccountEntity>()
            .WithMany()
            .HasForeignKey(e => e.AccountId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
