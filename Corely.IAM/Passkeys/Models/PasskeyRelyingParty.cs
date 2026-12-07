using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Corely.IAM.Passkeys.Models;

internal sealed partial record PasskeyRelyingParty(string Id, string Name)
{
    private const string LOCALHOST = "localhost";

    public static bool IsValidId(string id) => HostNamePattern().IsMatch(id);

    public byte[] IdHash() => SHA256.HashData(Encoding.UTF8.GetBytes(Id));

    public bool AllowsOrigin(string origin)
    {
        if (
            !Uri.TryCreate(origin, UriKind.Absolute, out var uri)
            || uri.GetLeftPart(UriPartial.Authority) != origin
        )
        {
            return false;
        }

        var local = Id == LOCALHOST;
        var secure = uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && local);
        return uri.Host == Id && secure && (uri.IsDefaultPort || local);
    }

    [GeneratedRegex(@"^(?!-)[a-z0-9-]{1,63}(?<!-)(\.(?!-)[a-z0-9-]{1,63}(?<!-))*$")]
    private static partial Regex HostNamePattern();
}
