using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Platform.Models;
using Corely.IAM.Security.Providers;
using Corely.IAM.TotpAuths.Entities;
using Corely.IAM.TotpAuths.Processors;
using Corely.IAM.TotpAuths.Providers;
using Corely.Security.Encryption;
using Corely.Security.Encryption.Factories;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.UnitTests.TotpAuths.Processors;

public class TotpAuthProcessorDecryptTests
{
    private const string NON_DEFAULT_PROVIDER = SymmetricEncryptionConstants.AES_CODE;
    private const string CURRENT_DEFAULT_PROVIDER = SymmetricEncryptionConstants.AES_GCM_CODE;

    private readonly ServiceFactory _serviceFactory = new();
    private readonly TotpAuthProcessor _processor;
    private readonly ITotpProvider _totpProvider;
    private readonly ISecurityConfigurationProvider _securityConfig;

    public TotpAuthProcessorDecryptTests()
    {
        _totpProvider = _serviceFactory.GetRequiredService<ITotpProvider>();
        _securityConfig = _serviceFactory.GetRequiredService<ISecurityConfigurationProvider>();

        _processor = new TotpAuthProcessor(
            _serviceFactory.GetRequiredService<IRepo<TotpAuthEntity>>(),
            _totpProvider,
            _securityConfig,
            new SymmetricEncryptionProviderFactory(CURRENT_DEFAULT_PROVIDER),
            new FixedSecurityPolicyProvider(SecurityPolicy.Default),
            TimeProvider.System,
            _serviceFactory.GetRequiredService<ILogger<TotpAuthProcessor>>()
        );
    }

    [Fact]
    public async Task VerifyTotp_ReadsASecretWrittenByAnOlderDefault()
    {
        var userId = Guid.CreateVersion7();
        var secret = _totpProvider.GenerateSecret();

        var encryptedSecret = new SymmetricEncryptionProviderFactory(NON_DEFAULT_PROVIDER)
            .GetDefaultProvider()
            .Encrypt(secret, _securityConfig.GetSystemSymmetricKey());

        Assert.StartsWith(NON_DEFAULT_PROVIDER, encryptedSecret);

        var totpAuthRepo = _serviceFactory.GetRequiredService<IRepo<TotpAuthEntity>>();
        await totpAuthRepo.CreateAsync(
            new TotpAuthEntity
            {
                Id = Guid.CreateVersion7(),
                UserId = userId,
                EncryptedSecret = encryptedSecret,
                IsEnabled = true,
            }
        );

        var result = await _processor.VerifyTotpCodeAsync(
            userId,
            _totpProvider.GenerateCode(secret)
        );

        Assert.True(result);
    }
}
