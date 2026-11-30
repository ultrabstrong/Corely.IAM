using Corely.IAM.Extensions;
using Corely.IAM.Passkeys.Entities;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models.Extensions;

namespace Corely.IAM.Passkeys.Models;

public record PasskeyAssertion(
    string CredentialId,
    string AuthenticatorData,
    string ClientDataJson,
    string Signature,
    string? UserHandle
)
{
    internal bool IsSignedBy(PasskeyEntity passkey, byte[] signedBytes) =>
        passkey.PublicKey.FromBase64Url() is { } publicKey
        && Signature.FromBase64Url() is { } signature
        && ((PasskeyAlgorithm)passkey.Algorithm).Verifies(publicKey, signedBytes, signature);
}
