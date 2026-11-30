using Corely.IAM.Passkeys.Entities;
using Corely.IAM.Passkeys.Models;

namespace Corely.IAM.Passkeys.Providers;

internal interface IWebAuthnProvider
{
    string CreateChallenge();

    string CreateUserHandle();

    string CreationOptionsJson(
        PasskeyRelyingParty relyingParty,
        string userHandle,
        string userName,
        string displayName,
        string challenge,
        int timeoutSeconds,
        IEnumerable<PasskeyEntity> existing
    );

    string RequestOptionsJson(
        PasskeyRelyingParty relyingParty,
        string challenge,
        int timeoutSeconds,
        IEnumerable<PasskeyEntity> allowed
    );

    PasskeyCheckResult CheckAttestation(
        PasskeyAttestation attestation,
        string challenge,
        PasskeyRelyingParty relyingParty
    );

    PasskeyCheckResult CheckAssertion(
        PasskeyAssertion assertion,
        string challenge,
        PasskeyRelyingParty relyingParty,
        PasskeyEntity passkey
    );
}
