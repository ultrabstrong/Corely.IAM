namespace Corely.IAM.Passkeys.Models;

public record Passkey(
    Guid Id,
    string Name,
    DateTime CreatedUtc,
    DateTime? LastUsedUtc,
    bool IsUserVerified
)
{
    public const int NAME_MAX_LENGTH = 100;
    internal const string DEFAULT_NAME_PREFIX = "Passkey";

    internal static string DefaultName(IEnumerable<string> takenNames)
    {
        var taken = takenNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var number = 1;
        while (taken.Contains($"{DEFAULT_NAME_PREFIX} {number}"))
            number++;
        return $"{DEFAULT_NAME_PREFIX} {number}";
    }
}
