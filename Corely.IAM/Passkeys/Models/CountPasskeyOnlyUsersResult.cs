using Corely.IAM.Models;

namespace Corely.IAM.Passkeys.Models;

public record CountPasskeyOnlyUsersResult(RetrieveResultCode ResultCode, string Message, int Count);
