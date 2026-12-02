using System.Buffers.Text;
using System.Security.Cryptography;

namespace Corely.IAM.Extensions;

internal static class StringExtensions
{
    private const int USERNAME_SUFFIX_LENGTH = 5;
    private const string USERNAME_SUFFIX_CHARACTERS =
        "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
    internal const int PKCE_VERIFIER_MIN_LENGTH = 43;
    internal const int PKCE_VERIFIER_MAX_LENGTH = 128;

    private static bool IsPkceVerifierCharacter(char c) =>
        char.IsAsciiLetterOrDigit(c) || c is '-' or '.' or '_' or '~';

    extension(string value)
    {
        public byte[] FromBase32()
        {
            var cleanInput = value.TrimEnd('=').ToUpperInvariant();
            var output = new byte[cleanInput.Length * 5 / 8];
            var buffer = 0;
            var bitsLeft = 0;
            var index = 0;

            foreach (var c in cleanInput)
            {
                var digit = c switch
                {
                    >= 'A' and <= 'Z' => c - 'A',
                    >= '2' and <= '7' => c - '2' + 26,
                    _ => throw new ArgumentException($"Invalid base32 character: {c}"),
                };

                buffer = (buffer << 5) | digit;
                bitsLeft += 5;

                if (bitsLeft >= 8)
                {
                    bitsLeft -= 8;
                    output[index++] = (byte)(buffer >> bitsLeft);
                }
            }

            return output;
        }

        public byte[]? FromBase64Url()
        {
            try
            {
                return Base64Url.DecodeFromChars(value);
            }
            catch (FormatException)
            {
                return null;
            }
        }

        public string ToDisplayRecoveryCode() => $"{value[..4]}-{value[4..]}";

        public string ToPkceS256Challenge() =>
            Base64Url.EncodeToString(SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(value)));

        public bool IsPkceS256VerifierFor(string challenge) =>
            value.Length is >= PKCE_VERIFIER_MIN_LENGTH and <= PKCE_VERIFIER_MAX_LENGTH
            && value.All(IsPkceVerifierCharacter)
            && CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.ASCII.GetBytes(value.ToPkceS256Challenge()),
                System.Text.Encoding.ASCII.GetBytes(challenge)
            );

        public string Truncated(int maxLength) =>
            value.Length <= maxLength ? value : value[..maxLength];

        public string CsvField()
        {
            var needsQuotes =
                value.IndexOfAny([',', '"', '\r', '\n']) >= 0
                || value.StartsWith(' ')
                || value.EndsWith(' ');
            var escaped = value.Replace("\"", "\"\"");
            var guarded =
                escaped.Length > 0 && "=+-@".Contains(escaped[0]) ? $"'{escaped}" : escaped;
            return needsQuotes || guarded != escaped ? $"\"{guarded}\"" : guarded;
        }

        public string EmailLocalPart()
        {
            var atIndex = value.IndexOf('@');
            return atIndex > 0 ? value[..atIndex] : value;
        }

        public string UsernameCandidate(int attempt) =>
            attempt == 0
                ? value.EmailLocalPart()
                : $"{value.EmailLocalPart()}-{RandomNumberGenerator.GetString(USERNAME_SUFFIX_CHARACTERS, USERNAME_SUFFIX_LENGTH)}";
    }
}
