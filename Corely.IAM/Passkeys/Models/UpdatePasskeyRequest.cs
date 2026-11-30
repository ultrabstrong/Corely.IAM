namespace Corely.IAM.Passkeys.Models;

public record UpdatePasskeyRequest(Guid PasskeyId, string Name);
