using Corely.IAM.Passkeys.Entities;
using Corely.IAM.Passkeys.Models;

namespace Corely.IAM.Passkeys.Mappers;

internal static class PasskeyMapper
{
    private const char TRANSPORT_SEPARATOR = ',';

    extension(PasskeyEntity entity)
    {
        public Passkey ToModel() =>
            new(
                entity.Id,
                entity.Name,
                entity.CreatedUtc,
                entity.LastUsedUtc,
                entity.IsUserVerified
            );

        public PasskeyCredentialDescriptor ToCredentialDescriptor() =>
            new(PasskeyEntity.CREDENTIAL_TYPE, entity.CredentialId, entity.TransportList());

        public IReadOnlyList<string> TransportList() =>
            entity.Transports.Split(
                TRANSPORT_SEPARATOR,
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );
    }

    extension(PasskeyAttestation attestation)
    {
        public PasskeyEntity ToEntity(Guid userId, string name, PasskeyCheckResult check)
        {
            var transports = string.Join(
                TRANSPORT_SEPARATOR,
                attestation.Transports.Where(t => !string.IsNullOrWhiteSpace(t)).Distinct()
            );
            return new PasskeyEntity
            {
                Id = Guid.CreateVersion7(),
                UserId = userId,
                CredentialId = attestation.CredentialId,
                PublicKey = attestation.PublicKey,
                Algorithm = attestation.Algorithm,
                SignCount = check.SignCount,
                Name = name,
                IsUserVerified = check.UserVerified,
                Transports =
                    transports.Length <= PasskeyEntity.TRANSPORTS_MAX_LENGTH
                        ? transports
                        : string.Empty,
            };
        }
    }
}
