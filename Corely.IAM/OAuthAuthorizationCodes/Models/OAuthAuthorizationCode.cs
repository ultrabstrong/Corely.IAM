namespace Corely.IAM.OAuthAuthorizationCodes.Models;

internal sealed record OAuthAuthorizationCode(Guid Id, string Secret)
{
    public override string ToString() => $"{Id:N}.{Secret}";

    public static bool TryParse(string? code, out OAuthAuthorizationCode parsed)
    {
        parsed = new(Guid.Empty, string.Empty);

        if (string.IsNullOrWhiteSpace(code))
            return false;

        var parts = code.Split('.', 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || !Guid.TryParseExact(parts[0], "N", out var id))
            return false;

        if (string.IsNullOrWhiteSpace(parts[1]))
            return false;

        parsed = new(id, parts[1]);
        return true;
    }
}
