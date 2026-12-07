using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;
using Corely.IAM.Passkeys.Entities;
using Corely.IAM.Passkeys.Enums;
using Corely.IAM.Passkeys.Mappers;
using Corely.IAM.Passkeys.Models;
using Corely.IAM.Users.Entities;

namespace Corely.IAM.Passkeys.Providers;

internal class WebAuthnProvider : IWebAuthnProvider
{
    private const string USER_VERIFICATION = "preferred";
    private const string RESIDENT_KEY = "required";
    private const string ATTESTATION = "none";
    private const int MILLISECONDS_PER_SECOND = 1000;

    private static readonly PasskeyAlgorithm[] _preferredAlgorithms =
    [
        PasskeyAlgorithm.Es256,
        PasskeyAlgorithm.Rs256,
    ];

    public string CreateChallenge() =>
        Base64Url.EncodeToString(
            RandomNumberGenerator.GetBytes(PasskeyChallengeEntity.CHALLENGE_BYTES)
        );

    public string CreateUserHandle() =>
        Base64Url.EncodeToString(
            RandomNumberGenerator.GetBytes(UserEntity.WEBAUTHN_USER_HANDLE_BYTES)
        );

    public string CreationOptionsJson(
        PasskeyRelyingParty relyingParty,
        string userHandle,
        string userName,
        string displayName,
        string challenge,
        int timeoutSeconds,
        IEnumerable<PasskeyEntity> existing
    ) =>
        JsonSerializer.Serialize(
            new
            {
                rp = new { id = relyingParty.Id, name = relyingParty.Name },
                user = new
                {
                    id = userHandle,
                    name = userName,
                    displayName,
                },
                challenge,
                pubKeyCredParams = _preferredAlgorithms.Select(a => new
                {
                    type = PasskeyEntity.CREDENTIAL_TYPE,
                    alg = (int)a,
                }),
                timeout = timeoutSeconds * MILLISECONDS_PER_SECOND,
                excludeCredentials = existing.Select(p => p.ToCredentialDescriptor()),
                authenticatorSelection = new
                {
                    residentKey = RESIDENT_KEY,
                    requireResidentKey = true,
                    userVerification = USER_VERIFICATION,
                },
                attestation = ATTESTATION,
            },
            JsonSerializerOptions.Web
        );

    public string RequestOptionsJson(
        PasskeyRelyingParty relyingParty,
        string challenge,
        int timeoutSeconds,
        IEnumerable<PasskeyEntity> allowed
    ) =>
        JsonSerializer.Serialize(
            new
            {
                challenge,
                rpId = relyingParty.Id,
                timeout = timeoutSeconds * MILLISECONDS_PER_SECOND,
                allowCredentials = allowed.Select(p => p.ToCredentialDescriptor()),
                userVerification = USER_VERIFICATION,
            },
            JsonSerializerOptions.Web
        );

    public PasskeyCheckResult CheckAttestation(
        PasskeyAttestation attestation,
        string challenge,
        PasskeyRelyingParty relyingParty
    )
    {
        var clientData = ClientData.Parse(attestation.ClientDataJson);
        if (clientData?.Matches(ClientData.CREATE_TYPE, challenge, relyingParty) != true)
            return PasskeyCheckResult.Failed(PasskeyCheckResultCode.InvalidClientDataError);

        var authenticatorData = AuthenticatorData.Parse(attestation.AuthenticatorData);
        if (authenticatorData?.CredentialId is null)
            return PasskeyCheckResult.Failed(PasskeyCheckResultCode.InvalidAuthenticatorDataError);

        if (authenticatorData.Failure(relyingParty) is { } failure)
            return PasskeyCheckResult.Failed(failure);

        if (!attestation.MatchesCredentialIn(authenticatorData))
            return PasskeyCheckResult.Failed(PasskeyCheckResultCode.CredentialMismatchError);

        if (!attestation.HasAcceptedKey())
            return PasskeyCheckResult.Failed(PasskeyCheckResultCode.UnsupportedAlgorithmError);

        if (!attestation.MatchesKeyIn(authenticatorData))
            return PasskeyCheckResult.Failed(PasskeyCheckResultCode.PublicKeyMismatchError);

        return new(
            PasskeyCheckResultCode.Valid,
            authenticatorData.SignCount,
            authenticatorData.UserVerified
        );
    }

    public PasskeyCheckResult CheckAssertion(
        PasskeyAssertion assertion,
        string challenge,
        PasskeyRelyingParty relyingParty,
        PasskeyEntity passkey
    )
    {
        var clientData = ClientData.Parse(assertion.ClientDataJson);
        if (clientData?.Matches(ClientData.GET_TYPE, challenge, relyingParty) != true)
            return PasskeyCheckResult.Failed(PasskeyCheckResultCode.InvalidClientDataError);

        var authenticatorData = AuthenticatorData.Parse(assertion.AuthenticatorData);
        if (authenticatorData is null)
            return PasskeyCheckResult.Failed(PasskeyCheckResultCode.InvalidAuthenticatorDataError);

        if (authenticatorData.Failure(relyingParty) is { } failure)
            return PasskeyCheckResult.Failed(failure);

        if (assertion.CredentialId != passkey.CredentialId)
            return PasskeyCheckResult.Failed(PasskeyCheckResultCode.CredentialMismatchError);

        if (!assertion.IsSignedBy(passkey, authenticatorData.SignedBytes(clientData)))
            return PasskeyCheckResult.Failed(PasskeyCheckResultCode.InvalidSignatureError);

        if (!authenticatorData.AdvancesSignCount(passkey.SignCount))
            return PasskeyCheckResult.Failed(PasskeyCheckResultCode.SignCountError);

        return new(
            PasskeyCheckResultCode.Valid,
            authenticatorData.SignCount,
            authenticatorData.UserVerified
        );
    }
}
