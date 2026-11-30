using System.Security.Cryptography;
using Corely.IAM.Passkeys.Enums;

namespace Corely.IAM.Passkeys.Models.Extensions;

internal static class PasskeyAlgorithmExtensions
{
    private const int ES256_KEY_SIZE = 256;
    private const int RS256_MINIMUM_KEY_SIZE = 2048;

    extension(PasskeyAlgorithm algorithm)
    {
        public bool AcceptsKey(byte[] subjectPublicKeyInfo)
        {
            try
            {
                switch (algorithm)
                {
                    case PasskeyAlgorithm.Es256:
                    {
                        using var ecdsa = ECDsa.Create();
                        ecdsa.ImportSubjectPublicKeyInfo(subjectPublicKeyInfo, out var read);
                        return read == subjectPublicKeyInfo.Length
                            && ecdsa.KeySize == ES256_KEY_SIZE;
                    }
                    case PasskeyAlgorithm.Rs256:
                    {
                        using var rsa = RSA.Create();
                        rsa.ImportSubjectPublicKeyInfo(subjectPublicKeyInfo, out var read);
                        return read == subjectPublicKeyInfo.Length
                            && rsa.KeySize >= RS256_MINIMUM_KEY_SIZE;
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

        public bool Verifies(byte[] subjectPublicKeyInfo, byte[] data, byte[] signature)
        {
            try
            {
                switch (algorithm)
                {
                    case PasskeyAlgorithm.Es256:
                    {
                        using var ecdsa = ECDsa.Create();
                        ecdsa.ImportSubjectPublicKeyInfo(subjectPublicKeyInfo, out _);
                        return ecdsa.VerifyData(
                            data,
                            signature,
                            HashAlgorithmName.SHA256,
                            DSASignatureFormat.Rfc3279DerSequence
                        );
                    }
                    case PasskeyAlgorithm.Rs256:
                    {
                        using var rsa = RSA.Create();
                        rsa.ImportSubjectPublicKeyInfo(subjectPublicKeyInfo, out _);
                        return rsa.VerifyData(
                            data,
                            signature,
                            HashAlgorithmName.SHA256,
                            RSASignaturePadding.Pkcs1
                        );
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
    }
}
