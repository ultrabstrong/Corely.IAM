namespace Corely.IAM.Passkeys.Models;

internal record PasskeyCredentialDescriptor(
    string Type,
    string Id,
    IReadOnlyList<string> Transports
);
