using Corely.IAM.Security.Providers;
using Corely.Security.Encryption.Factories;

namespace Corely.IAM.IdentityProviders.Providers;

internal sealed class IdentityProviderCredentialCipher(
    ISecurityConfigurationProvider securityConfigurationProvider,
    ISymmetricEncryptionProviderFactory encryptionProviderFactory
)
{
    public string Encrypt(string plaintext) =>
        encryptionProviderFactory
            .GetDefaultProvider()
            .Encrypt(plaintext, securityConfigurationProvider.GetSystemSymmetricKey());

    public string Decrypt(string encrypted) =>
        encryptionProviderFactory
            .GetProviderForDecrypting(encrypted)
            .Decrypt(encrypted, securityConfigurationProvider.GetSystemSymmetricKey());
}
