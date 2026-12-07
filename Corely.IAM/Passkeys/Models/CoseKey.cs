using System.Buffers.Binary;
using System.Security.Cryptography;
using Corely.IAM.Passkeys.Enums;

namespace Corely.IAM.Passkeys.Models;

internal sealed record CoseKey(
    IReadOnlyDictionary<int, int> Numbers,
    IReadOnlyDictionary<int, byte[]> Bytes
)
{
    private const int KEY_TYPE = 1;
    private const int ALGORITHM = 3;
    private const int EC2_CURVE = -1;
    private const int EC2_X = -2;
    private const int EC2_Y = -3;
    private const int RSA_MODULUS = -1;
    private const int RSA_EXPONENT = -2;
    private const int KEY_TYPE_EC2 = 2;
    private const int KEY_TYPE_RSA = 3;
    private const int CURVE_P256 = 1;
    private const int MAX_ENTRIES = 16;

    private const int MAJOR_UNSIGNED = 0;
    private const int MAJOR_NEGATIVE = 1;
    private const int MAJOR_BYTES = 2;
    private const int MAJOR_MAP = 5;
    private const int INLINE_LIMIT = 24;

    public static CoseKey? Read(ReadOnlySpan<byte> bytes)
    {
        var offset = 0;
        if (
            !TryReadHead(bytes, ref offset, out var major, out var count)
            || major != MAJOR_MAP
            || count > MAX_ENTRIES
        )
            return null;

        var numbers = new Dictionary<int, int>();
        var byteStrings = new Dictionary<int, byte[]>();
        for (var i = 0; i < count; i++)
        {
            if (
                !TryReadInteger(bytes, ref offset, out var label)
                || numbers.ContainsKey(label)
                || byteStrings.ContainsKey(label)
                || !TryReadHead(bytes, ref offset, out var valueMajor, out var value)
            )
                return null;

            switch (valueMajor)
            {
                case MAJOR_UNSIGNED:
                    numbers[label] = value;
                    break;
                case MAJOR_NEGATIVE:
                    numbers[label] = -1 - value;
                    break;
                case MAJOR_BYTES when value <= bytes.Length - offset:
                    byteStrings[label] = bytes.Slice(offset, value).ToArray();
                    offset += value;
                    break;
                default:
                    return null;
            }
        }

        return new(numbers, byteStrings);
    }

    public bool Matches(PasskeyAlgorithm algorithm, byte[] subjectPublicKeyInfo)
    {
        if (Numbers.GetValueOrDefault(ALGORITHM) != (int)algorithm)
            return false;

        try
        {
            switch (algorithm)
            {
                case PasskeyAlgorithm.Es256:
                {
                    using var ecdsa = ECDsa.Create();
                    ecdsa.ImportSubjectPublicKeyInfo(subjectPublicKeyInfo, out _);
                    var point = ecdsa.ExportParameters(false).Q;
                    return Numbers.GetValueOrDefault(KEY_TYPE) == KEY_TYPE_EC2
                        && Numbers.GetValueOrDefault(EC2_CURVE) == CURVE_P256
                        && SameNumber(Bytes.GetValueOrDefault(EC2_X), point.X)
                        && SameNumber(Bytes.GetValueOrDefault(EC2_Y), point.Y);
                }
                case PasskeyAlgorithm.Rs256:
                {
                    using var rsa = RSA.Create();
                    rsa.ImportSubjectPublicKeyInfo(subjectPublicKeyInfo, out _);
                    var parameters = rsa.ExportParameters(false);
                    return Numbers.GetValueOrDefault(KEY_TYPE) == KEY_TYPE_RSA
                        && SameNumber(Bytes.GetValueOrDefault(RSA_MODULUS), parameters.Modulus)
                        && SameNumber(Bytes.GetValueOrDefault(RSA_EXPONENT), parameters.Exponent);
                }
                default:
                    return false;
            }
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static bool SameNumber(byte[]? left, byte[]? right) =>
        left is not null
        && right is not null
        && left.AsSpan().TrimStart((byte)0).SequenceEqual(right.AsSpan().TrimStart((byte)0));

    private static bool TryReadInteger(ReadOnlySpan<byte> bytes, ref int offset, out int value)
    {
        value = 0;
        if (!TryReadHead(bytes, ref offset, out var major, out var raw))
            return false;
        value = major switch
        {
            MAJOR_UNSIGNED => raw,
            MAJOR_NEGATIVE => -1 - raw,
            _ => 0,
        };
        return major is MAJOR_UNSIGNED or MAJOR_NEGATIVE;
    }

    private static bool TryReadHead(
        ReadOnlySpan<byte> bytes,
        ref int offset,
        out int major,
        out int value
    )
    {
        major = 0;
        value = 0;
        if (offset >= bytes.Length)
            return false;

        var initial = bytes[offset++];
        major = initial >> 5;
        var info = initial & 0x1F;
        if (info < INLINE_LIMIT)
        {
            value = info;
            return true;
        }

        var length = info switch
        {
            24 => 1,
            25 => 2,
            26 => 4,
            _ => 0,
        };
        if (length == 0 || offset + length > bytes.Length)
            return false;

        var raw = bytes.Slice(offset, length);
        offset += length;
        var number = length switch
        {
            1 => raw[0],
            2 => BinaryPrimitives.ReadUInt16BigEndian(raw),
            _ => BinaryPrimitives.ReadUInt32BigEndian(raw),
        };
        if (number > int.MaxValue)
            return false;

        value = (int)number;
        return true;
    }
}
