using System.Buffers.Binary;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Corely.IAM.Passkeys.Models;

namespace Corely.IAM.UnitTests;

internal sealed class FakeAuthenticator : IDisposable
{
    public const string RP_ID = "example.com";
    public const string ORIGIN = "https://example.com";
    public const byte USER_PRESENT = 0x01;
    public const byte USER_VERIFIED = 0x04;
    private const byte ATTESTED_CREDENTIAL_DATA = 0x40;
    private const int ES256 = -7;
    private const int RS256 = -257;

    private readonly ECDsa? _ecdsa;
    private readonly RSA? _rsa;

    private FakeAuthenticator(ECDsa? ecdsa, RSA? rsa)
    {
        _ecdsa = ecdsa;
        _rsa = rsa;
    }

    public static FakeAuthenticator Es256() =>
        new(ECDsa.Create(ECCurve.NamedCurves.nistP256), null);

    public static FakeAuthenticator Rs256() => new(null, RSA.Create(2048));

    public byte[] CredentialIdBytes { get; } = RandomNumberGenerator.GetBytes(16);

    public string CredentialId => Base64Url.EncodeToString(CredentialIdBytes);

    public int Algorithm => _ecdsa != null ? ES256 : RS256;

    public string PublicKey =>
        Base64Url.EncodeToString(
            _ecdsa?.ExportSubjectPublicKeyInfo() ?? _rsa!.ExportSubjectPublicKeyInfo()
        );

    public uint SignCount { get; set; }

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
            _ecdsa?.SignData(
                signed,
                HashAlgorithmName.SHA256,
                DSASignatureFormat.Rfc3279DerSequence
            ) ?? _rsa!.SignData(signed, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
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
        bytes.Add(withCredential ? (byte)(flags | ATTESTED_CREDENTIAL_DATA) : flags);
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
        }
        return [.. bytes];
    }

    public void Dispose()
    {
        _ecdsa?.Dispose();
        _rsa?.Dispose();
    }
}
