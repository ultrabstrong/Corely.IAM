using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.BasicAuths.Entities;
using Corely.IAM.BasicAuths.Mappers;
using Corely.IAM.BasicAuths.Models;
using Corely.IAM.FederatedIdentities.Entities;
using Corely.IAM.Platform.Providers;
using Corely.IAM.Security.Mappers;
using Corely.IAM.Validators;
using Corely.Security.Hashing.Factories;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.BasicAuths.Processors;

internal class BasicAuthProcessor(
    IRepo<BasicAuthEntity> basicAuthRepo,
    IReadonlyRepo<FederatedIdentityEntity> federatedIdentityRepo,
    ISecurityPolicyProvider securityPolicyProvider,
    IHashProviderFactory hashProviderFactory,
    IValidationProvider validationProvider,
    ILogger<BasicAuthProcessor> logger
) : IBasicAuthProcessor
{
    public async Task<CreateBasicAuthResult> CreateBasicAuthAsync(CreateBasicAuthRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var existingAuth = await basicAuthRepo.GetAsync(e => e.UserId == request.UserId);
        if (existingAuth != null)
        {
            logger.LogWarning("Basic auth already exists for UserId {UserId}", request.UserId);
            return new CreateBasicAuthResult(
                CreateBasicAuthResultCode.BasicAuthExistsError,
                $"Basic auth already exists for UserId {request.UserId}",
                Guid.Empty
            );
        }

        var basicAuth = request.ToBasicAuth(hashProviderFactory);
        var validation = validationProvider.ValidateAndLog(basicAuth);
        if (!validation.IsValid)
        {
            return new CreateBasicAuthResult(
                CreateBasicAuthResultCode.ValidationError,
                validation.Message,
                Guid.Empty
            );
        }

        var passwordValidationResults = (
            await securityPolicyProvider.GetPolicyAsync()
        ).ValidatePassword(request.Password);
        if (!passwordValidationResults.IsSuccess)
        {
            return new CreateBasicAuthResult(
                CreateBasicAuthResultCode.PasswordValidationError,
                string.Join(" ", passwordValidationResults.ValidationFailures),
                Guid.Empty
            );
        }

        var basicAuthEntity = basicAuth.ToEntity();

        logger.LogDebug("Creating basic auth for UserId {UserId}", request.UserId);
        basicAuthEntity.Id = Guid.CreateVersion7();
        var created = await basicAuthRepo.CreateAsync(basicAuthEntity);
        return new CreateBasicAuthResult(
            CreateBasicAuthResultCode.Success,
            string.Empty,
            created.Id
        );
    }

    public async Task<UpdateBasicAuthResult> UpdateBasicAuthAsync(UpdateBasicAuthRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var existingAuth = await basicAuthRepo.GetAsync(e => e.UserId == request.UserId);
        if (existingAuth == null)
        {
            logger.LogWarning("No basic auth found for UserId {UserId}", request.UserId);
            return new UpdateBasicAuthResult(
                UpdateBasicAuthResultCode.BasicAuthNotFoundError,
                $"No basic auth found for UserId {request.UserId}"
            );
        }

        var basicAuth = request.ToBasicAuth(hashProviderFactory);
        basicAuth.Id = existingAuth.Id;
        var validation = validationProvider.ValidateAndLog(basicAuth);
        if (!validation.IsValid)
        {
            return new UpdateBasicAuthResult(
                UpdateBasicAuthResultCode.ValidationError,
                validation.Message
            );
        }

        var passwordValidationResults = (
            await securityPolicyProvider.GetPolicyAsync()
        ).ValidatePassword(request.Password);
        if (!passwordValidationResults.IsSuccess)
        {
            return new UpdateBasicAuthResult(
                UpdateBasicAuthResultCode.PasswordValidationError,
                string.Join(" ", passwordValidationResults.ValidationFailures)
            );
        }

        logger.LogDebug("Updating basic auth for UserId {UserId}", request.UserId);
        existingAuth.Password = basicAuth.Password.ToHashString()!;
        await basicAuthRepo.UpdateAsync(existingAuth);
        return new UpdateBasicAuthResult(UpdateBasicAuthResultCode.Success, string.Empty);
    }

    public async Task<VerifyBasicAuthResult> VerifyBasicAuthAsync(VerifyBasicAuthRequest request)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var basicAuthEntity = await basicAuthRepo.GetAsync(e => e.UserId == request.UserId);
        var basicAuth = basicAuthEntity?.ToModel(hashProviderFactory);

        if (basicAuth == null)
        {
            logger.LogInformation("No basic auth found for UserId {UserId}", request.UserId);
            return new VerifyBasicAuthResult(
                VerifyBasicAuthResultCode.UserNotFoundError,
                $"No basic auth found for UserId {request.UserId}",
                false
            );
        }

        var isValid = basicAuth.Password.Verify(request.Password);

        if (isValid)
        {
            await UpgradeStoredHashIfNeededAsync(basicAuthEntity!, request.Password);
        }

        return new VerifyBasicAuthResult(VerifyBasicAuthResultCode.Success, string.Empty, isValid);
    }

    private async Task UpgradeStoredHashIfNeededAsync(BasicAuthEntity entity, string password)
    {
        try
        {
            if (!hashProviderFactory.GetDefaultProvider().NeedsRehash(entity.Password))
            {
                return;
            }

            entity.Password = password
                .ToHashedValueFromPlainText(hashProviderFactory)
                .ToHashString()!;
            await basicAuthRepo.UpdateAsync(entity);

            logger.LogInformation(
                "Upgraded stored password hash for UserId {UserId}",
                entity.UserId
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Failed to upgrade stored password hash for UserId {UserId}",
                entity.UserId
            );
        }
    }

    public async Task<DeleteBasicAuthResult> DeleteBasicAuthAsync(Guid userId)
    {
        var basicAuth = await basicAuthRepo.GetAsync(e => e.UserId == userId);
        if (basicAuth == null)
        {
            return new DeleteBasicAuthResult(
                DeleteBasicAuthResultCode.NotFoundError,
                "No password set for this user"
            );
        }

        var hasFederatedIdentity = await federatedIdentityRepo.AnyAsync(e => e.UserId == userId);
        if (!hasFederatedIdentity)
        {
            return new DeleteBasicAuthResult(
                DeleteBasicAuthResultCode.LastAuthMethodError,
                "Cannot remove the only authentication method"
            );
        }

        await basicAuthRepo.DeleteAsync(basicAuth);
        logger.LogDebug("Basic auth deleted for UserId {UserId}", userId);
        return new DeleteBasicAuthResult(DeleteBasicAuthResultCode.Success, string.Empty);
    }
}
