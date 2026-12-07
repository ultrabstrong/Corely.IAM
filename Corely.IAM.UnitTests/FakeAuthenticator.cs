using System.Buffers.Binary;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Corely.IAM.Passkeys.Models;

namespace Corely.IAM.UnitTests;

internal sealed class FakeAuthenticator(ECDsa? ecdsa, RSA? rsa) : IDisposable
{
    public const string RP_ID = "example.com";
    public const string ORIGIN = "https://example.com";
    public const byte USER_PRESENT = 0x01;
    public const byte USER_VERIFIED = 0x04;
    private const byte ATTESTED_CREDENTIAL_DATA = 0x40;
    private const int ES256 = -7;
    private const int RS256 = -257;

    public static FakeAuthenticator Es256() =>
        new(ECDsa.Create(ECCurve.NamedCurves.nistP256), null);

    public static FakeAuthenticator Es256On(ECCurve curve) => new(ECDsa.Create(curve), null);

    public static FakeAuthenticator Rs256() => new(null, RSA.Create(2048));

    public byte[] CredentialIdBytes { get; } = RandomNumberGenerator.GetBytes(16);

    public string CredentialId => Base64Url.EncodeToString(CredentialIdBytes);

    public int Algorithm => ecdsa != null ? ES256 : RS256;

    public string PublicKey =>
        Base64Url.EncodeToString(
            ecdsa?.ExportSubjectPublicKeyInfo() ?? rsa!.ExportSubjectPublicKeyInfo()
        );

    public uint SignCount { get; set; }

    public byte Backup { get; set; }

    public byte[]? CoseKeyOverride { get; set; }

    public byte[] CoseKey()
    {
        if (ecdsa != null)
        {
            var point = ecdsa.ExportParameters(false).Q;
            return
            [
                0xA5,
                0x01,
                0x02,
                0x03,
                0x26,
                0x20,
                0x01,
                0x21,
                0x58,
                (byte)point.X!.Length,
                .. point.X,
                0x22,
                0x58,
                (byte)point.Y!.Length,
                .. point.Y,
            ];
        }

        var parameters = rsa!.ExportParameters(false);
        var modulusLength = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(modulusLength, (ushort)parameters.Modulus!.Length);
        return
        [
            0xA4,
            0x01,
            0x03,
            0x03,
            0x39,
            0x01,
            0x00,
            0x20,
            0x59,
            .. modulusLength,
            .. parameters.Modulus,
            0x21,
            (byte)(0x40 | parameters.Exponent!.Length),
            .. parameters.Exponent,
        ];
    }

    public PasskeyAttestation Attest(
        string challenge,
        string rpId = RP_ID,
        string origin = ORIGIN,
        byte flags = USER_PRESENT | USER_VERIFIED,
        string type = "webauthn.create"
    ) =>
        new(
            CredentialId,
            PublicKey,
            Algorithm,
            Base64Url.EncodeToString(AuthenticatorData(rpId, flags, true)),
            ClientDataJson(type, challenge, origin),
            ["internal"]
        );

    public PasskeyAssertion Assert(
        string challenge,
        string? userHandle = null,
        string rpId = RP_ID,
        string origin = ORIGIN,
        byte flags = USER_PRESENT | USER_VERIFIED,
        string type = "webauthn.get"
    )
    {
        var authenticatorData = AuthenticatorData(rpId, flags, false);
        var clientData = ClientDataJson(type, challenge, origin);
        byte[] signed =
        [
            .. authenticatorData,
            .. SHA256.HashData(Base64Url.DecodeFromChars(clientData)),
        ];
        var signature =
            ecdsa?.SignData(signed, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)
            ?? rsa!.SignData(signed, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return new(
            CredentialId,
            Base64Url.EncodeToString(authenticatorData),
            clientData,
            Base64Url.EncodeToString(signature),
            userHandle
        );
    }

    public static string ClientDataJson(
        string type,
        string challenge,
        string origin,
        bool crossOrigin = false
    ) =>
        Base64Url.EncodeToString(
            Encoding.UTF8.GetBytes(
                JsonSerializer.Serialize(
                    new
                    {
                        type,
                        challenge,
                        origin,
                        crossOrigin,
                    }
                )
            )
        );

    public static string ChallengeOf(string optionsJson) =>
        JsonDocument.Parse(optionsJson).RootElement.GetProperty("challenge").GetString()!;

    public byte[] AuthenticatorData(string rpId, byte flags, bool withCredential)
    {
        var bytes = new List<byte>(SHA256.HashData(Encoding.UTF8.GetBytes(rpId)));
        bytes.Add((byte)((withCredential ? flags | ATTESTED_CREDENTIAL_DATA : flags) | Backup));
        var count = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(count, SignCount);
        bytes.AddRange(count);
        if (withCredential)
        {
            bytes.AddRange(new byte[16]);
            var length = new byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(length, (ushort)CredentialIdBytes.Length);
            bytes.AddRange(length);
            bytes.AddRange(CredentialIdBytes);
            bytes.AddRange(CoseKeyOverride ?? CoseKey());
        }
        return [.. bytes];
    }

    public void Dispose()
    {
        ecdsa?.Dispose();
        rsa?.Dispose();
    }
}
