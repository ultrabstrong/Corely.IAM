using System.Buffers.Text;
using Corely.IAM.Extensions;
using Corely.IAM.Passkeys.Entities;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Models.Extensions;

namespace Corely.IAM.Passkeys.Models;

public record PasskeyAttestation(
    string CredentialId,
    string PublicKey,
    int Algorithm,
    string AuthenticatorData,
    string ClientDataJson,
    IReadOnlyList<string> Transports
)
{
    internal bool MatchesCredentialIn(AuthenticatorData authenticatorData) =>
        CredentialId.FromBase64Url() is { } credentialId
        && authenticatorData.CredentialId is { } expected
        && credentialId.Length <= PasskeyEntity.CREDENTIAL_ID_MAX_BYTES
        && Base64Url.EncodeToString(credentialId) == CredentialId
        && credentialId.AsSpan().SequenceEqual(expected);

    internal bool MatchesKeyIn(AuthenticatorData authenticatorData) =>
        authenticatorData.CredentialPublicKey is { } reported
        && PublicKey.FromBase64Url() is { } publicKey
        && reported.Matches((PasskeyAlgorithm)Algorithm, publicKey);

    internal bool HasAcceptedKey() =>
        Enum.IsDefined((PasskeyAlgorithm)Algorithm)
        && PublicKey.Length <= PasskeyEntity.PUBLIC_KEY_MAX_LENGTH
        && PublicKey.FromBase64Url() is { } publicKey
        && ((PasskeyAlgorithm)Algorithm).AcceptsKey(publicKey);
}
