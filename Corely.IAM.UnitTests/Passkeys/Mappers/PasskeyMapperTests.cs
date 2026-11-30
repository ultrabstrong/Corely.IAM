using Corely.IAM.Passkeys.Entities;
using Corely.IAM.Passkeys.Mappers;
using Corely.IAM.Passkeys.Models;

namespace Corely.IAM.UnitTests.Passkeys.Mappers;

public class PasskeyMapperTests
{
    [Fact]
    public void ToEntity_TakesTheAttestationAndTheCheck()
    {
        var userId = Guid.CreateVersion7();
        var attestation = new PasskeyAttestation(
            "cred",
            "key",
            -7,
            "data",
            "client",
            ["internal", "hybrid", "internal", " "]
        );

        var entity = attestation.ToEntity(
            userId,
            "Laptop",
            new PasskeyCheckResult(PasskeyCheckResultCode.Valid, 9, true)
        );

        Assert.Equal(userId, entity.UserId);
        Assert.Equal("cred", entity.CredentialId);
        Assert.Equal("key", entity.PublicKey);
        Assert.Equal(-7, entity.Algorithm);
        Assert.Equal(9, entity.SignCount);
        Assert.Equal("Laptop", entity.Name);
        Assert.True(entity.IsUserVerified);
        Assert.Equal("internal,hybrid", entity.Transports);
        Assert.Equal(["internal", "hybrid"], entity.TransportList());
    }

    [Fact]
    public void ToEntity_DropsTransports_ThatDoNotFit()
    {
        var attestation = new PasskeyAttestation(
            "cred",
            "key",
            -7,
            "data",
            "client",
            [new string('x', PasskeyEntity.TRANSPORTS_MAX_LENGTH + 1)]
        );

        var entity = attestation.ToEntity(
            Guid.CreateVersion7(),
            "Laptop",
            new PasskeyCheckResult(PasskeyCheckResultCode.Valid, 0, false)
        );

        Assert.Empty(entity.Transports);
        Assert.Empty(entity.TransportList());
    }

    [Fact]
    public void ToCredentialDescriptor_NamesTheCredentialAndItsTransports()
    {
        var entity = new PasskeyEntity { CredentialId = "cred", Transports = "internal,usb" };

        var descriptor = entity.ToCredentialDescriptor();

        Assert.Equal(PasskeyEntity.CREDENTIAL_TYPE, descriptor.Type);
        Assert.Equal("cred", descriptor.Id);
        Assert.Equal(["internal", "usb"], descriptor.Transports);
    }

    [Fact]
    public void ToModel_LeavesOutTheKeyMaterial()
    {
        var entity = new PasskeyEntity
        {
            Id = Guid.CreateVersion7(),
            Name = "Phone",
            CredentialId = "cred",
            PublicKey = "key",
            IsUserVerified = true,
            CreatedUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            LastUsedUtc = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc),
        };

        Assert.Equal(
            new Passkey(entity.Id, "Phone", entity.CreatedUtc, entity.LastUsedUtc, true),
            entity.ToModel()
        );
    }
}
