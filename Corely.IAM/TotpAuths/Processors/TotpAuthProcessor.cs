using Corely.Common.Extensions;
using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Security.Providers;
using Corely.IAM.TotpAuths.Entities;
using Corely.IAM.TotpAuths.Models;
using Corely.IAM.TotpAuths.Providers;
using Corely.Security.Encryption.Factories;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.TotpAuths.Processors;

internal class TotpAuthProcessor(
    IRepo<TotpAuthEntity> totpAuthRepo,
    ITotpProvider totpProvider,
    ISecurityConfigurationProvider securityConfigProvider,
    ISymmetricEncryptionProviderFactory encryptionProviderFactory,
    ILogger<TotpAuthProcessor> logger
) : ITotpAuthProcessor
{
    private readonly IRepo<TotpAuthEntity> _totpAuthRepo = totpAuthRepo.ThrowIfNull(
        nameof(totpAuthRepo)
    );
    private readonly ITotpProvider _totpProvider = totpProvider.ThrowIfNull(nameof(totpProvider));
    private readonly ISecurityConfigurationProvider _securityConfigProvider =
        securityConfigProvider.ThrowIfNull(nameof(securityConfigProvider));
    private readonly ISymmetricEncryptionProviderFactory _encryptionProviderFactory =
        encryptionProviderFactory.ThrowIfNull(nameof(encryptionProviderFactory));
    private readonly ILogger<TotpAuthProcessor> _logger = logger.ThrowIfNull(nameof(logger));

    public async Task<EnableTotpResult> EnableTotpAsync(
        Guid userId,
        string issuer,
        string userLabel
    )
    {
        var existing = await _totpAuthRepo.GetAsync(e => e.UserId == userId);
        if (existing is { IsEnabled: true })
        {
            return new EnableTotpResult(
                EnableTotpResultCode.AlreadyEnabledError,
                "TOTP is already enabled",
                null,
                null,
                null
            );
        }

        var secret = _totpProvider.GenerateSecret();
        var setupUri = _totpProvider.GenerateSetupUri(secret, issuer, userLabel);
        var encryptedSecret = EncryptWithSystemKey(secret);

        if (existing != null)
        {
            existing.EncryptedSecret = encryptedSecret;
            existing.IsEnabled = false;
            await _totpAuthRepo.UpdateAsync(existing);
        }
        else
        {
            await _totpAuthRepo.CreateAsync(
                new TotpAuthEntity
                {
                    Id = Guid.CreateVersion7(),
                    UserId = userId,
                    EncryptedSecret = encryptedSecret,
                    IsEnabled = false,
                }
            );
        }

        _logger.LogDebug("TOTP setup initiated for UserId {UserId}", userId);

        return new EnableTotpResult(
            EnableTotpResultCode.Success,
            string.Empty,
            secret,
            setupUri,
            null
        );
    }

    public async Task<ConfirmTotpResult> ConfirmTotpAsync(Guid userId, string code)
    {
        var totpAuth = await _totpAuthRepo.GetAsync(e => e.UserId == userId);
        if (totpAuth == null)
        {
            return new ConfirmTotpResult(
                ConfirmTotpResultCode.NotFoundError,
                "No TOTP setup found"
            );
        }

        if (totpAuth.IsEnabled)
        {
            return new ConfirmTotpResult(
                ConfirmTotpResultCode.AlreadyEnabledError,
                "TOTP is already enabled"
            );
        }

        var secret = DecryptWithSystemKey(totpAuth.EncryptedSecret);
        if (!_totpProvider.ValidateCode(secret, code))
        {
            return new ConfirmTotpResult(
                ConfirmTotpResultCode.InvalidCodeError,
                "Invalid TOTP code"
            );
        }

        totpAuth.IsEnabled = true;
        await _totpAuthRepo.UpdateAsync(totpAuth);

        _logger.LogDebug("TOTP confirmed and enabled for UserId {UserId}", userId);

        return new ConfirmTotpResult(ConfirmTotpResultCode.Success, string.Empty);
    }

    public async Task<DisableTotpResult> DisableTotpAsync(Guid userId, string code)
    {
        var totpAuth = await _totpAuthRepo.GetAsync(e => e.UserId == userId);
        if (totpAuth is not { IsEnabled: true })
        {
            return new DisableTotpResult(
                DisableTotpResultCode.NotFoundError,
                "TOTP is not enabled"
            );
        }

        var secret = DecryptWithSystemKey(totpAuth.EncryptedSecret);
        if (!_totpProvider.ValidateCode(secret, code))
        {
            return new DisableTotpResult(
                DisableTotpResultCode.InvalidCodeError,
                "Invalid TOTP code"
            );
        }

        await _totpAuthRepo.DeleteAsync(totpAuth);

        _logger.LogDebug("TOTP disabled for UserId {UserId}", userId);

        return new DisableTotpResult(DisableTotpResultCode.Success, string.Empty);
    }

    public async Task<bool> VerifyTotpCodeAsync(Guid userId, string code)
    {
        var totpAuth = await _totpAuthRepo.GetAsync(e => e.UserId == userId);
        return totpAuth is { IsEnabled: true }
            && _totpProvider.ValidateCode(DecryptWithSystemKey(totpAuth.EncryptedSecret), code);
    }

    public async Task<bool> IsTotpEnabledAsync(Guid userId)
    {
        var totpAuth = await _totpAuthRepo.GetAsync(e => e.UserId == userId);
        return totpAuth is { IsEnabled: true };
    }

    private string EncryptWithSystemKey(string plaintext)
    {
        var systemKeyProvider = _securityConfigProvider.GetSystemSymmetricKey();
        return _encryptionProviderFactory
            .GetDefaultProvider()
            .Encrypt(plaintext, systemKeyProvider);
    }

    private string DecryptWithSystemKey(string encryptedValue)
    {
        var systemKeyProvider = _securityConfigProvider.GetSystemSymmetricKey();
        return _encryptionProviderFactory
            .GetProviderForDecrypting(encryptedValue)
            .Decrypt(encryptedValue, systemKeyProvider);
    }
}
