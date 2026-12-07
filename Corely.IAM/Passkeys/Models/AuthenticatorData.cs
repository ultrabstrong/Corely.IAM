using System.Buffers.Binary;
using System.Security.Cryptography;
using Corely.IAM.Extensions;

namespace Corely.IAM.Passkeys.Models;

internal sealed record AuthenticatorData(
    byte[] RpIdHash,
    byte Flags,
    uint SignCount,
    byte[]? CredentialId,
    CoseKey? CredentialPublicKey,
    byte[] Bytes
)
{
    private const int RP_ID_HASH_LENGTH = 32;
    private const int HEADER_LENGTH = RP_ID_HASH_LENGTH + 1 + 4;
    private const int AAGUID_LENGTH = 16;
    private const byte USER_PRESENT = 0x01;
    private const byte USER_VERIFIED = 0x04;
    private const byte BACKUP_ELIGIBLE = 0x08;
    private const byte BACKUP_STATE = 0x10;
    private const byte ATTESTED_CREDENTIAL_DATA = 0x40;

    public bool UserPresent => (Flags & USER_PRESENT) != 0;
    public bool UserVerified => (Flags & USER_VERIFIED) != 0;
    public bool BackupEligible => (Flags & BACKUP_ELIGIBLE) != 0;
    public bool BackedUp => (Flags & BACKUP_STATE) != 0;

    public static AuthenticatorData? Parse(string authenticatorData) =>
        authenticatorData.FromBase64Url() is { } bytes ? Parse(bytes) : null;

    public static AuthenticatorData? Parse(byte[] bytes)
    {
        if (bytes.Length < HEADER_LENGTH)
            return null;

        var span = bytes.AsSpan();
        var flags = span[RP_ID_HASH_LENGTH];
        var signCount = BinaryPrimitives.ReadUInt32BigEndian(span[(RP_ID_HASH_LENGTH + 1)..]);

        byte[]? credentialId = null;
        CoseKey? credentialPublicKey = null;
        if ((flags & ATTESTED_CREDENTIAL_DATA) != 0)
        {
            var lengthOffset = HEADER_LENGTH + AAGUID_LENGTH;
            if (bytes.Length < lengthOffset + 2)
                return null;

            var length = BinaryPrimitives.ReadUInt16BigEndian(span[lengthOffset..]);
            var idOffset = lengthOffset + 2;
            if (length == 0 || bytes.Length < idOffset + length)
                return null;

            credentialId = span.Slice(idOffset, length).ToArray();
            credentialPublicKey = CoseKey.Read(span[(idOffset + length)..]);
            if (credentialPublicKey is null)
                return null;
        }

        return new(
            span[..RP_ID_HASH_LENGTH].ToArray(),
            flags,
            signCount,
            credentialId,
            credentialPublicKey,
            bytes
        );
    }

    public bool IsFor(PasskeyRelyingParty relyingParty) =>
        CryptographicOperations.FixedTimeEquals(RpIdHash, relyingParty.IdHash());

    public PasskeyCheckResultCode? Failure(PasskeyRelyingParty relyingParty) =>
        !IsFor(relyingParty) ? PasskeyCheckResultCode.RelyingPartyMismatchError
        : !UserPresent ? PasskeyCheckResultCode.UserNotPresentError
        : BackedUp && !BackupEligible ? PasskeyCheckResultCode.InvalidAuthenticatorDataError
        : null;

    public byte[] SignedBytes(ClientData clientData) =>
        [.. Bytes, .. SHA256.HashData(clientData.Bytes)];

    public bool AdvancesSignCount(long storedSignCount) =>
        (SignCount == 0 && storedSignCount == 0) || SignCount > storedSignCount;
}
