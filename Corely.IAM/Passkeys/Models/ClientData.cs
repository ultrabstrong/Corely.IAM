using System.Text.Json;
using Corely.IAM.Extensions;

namespace Corely.IAM.Passkeys.Models;

internal sealed record ClientData(
    string Type,
    string Challenge,
    string Origin,
    bool CrossOrigin,
    byte[] Bytes
)
{
    public const string CREATE_TYPE = "webauthn.create";
    public const string GET_TYPE = "webauthn.get";

    public static ClientData? Parse(string clientDataJson)
    {
        var bytes = clientDataJson.FromBase64Url();
        if (bytes is null)
            return null;

        try
        {
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            if (
                !root.TryGetProperty("type", out var type)
                || !root.TryGetProperty("challenge", out var challenge)
                || !root.TryGetProperty("origin", out var origin)
                || type.ValueKind != JsonValueKind.String
                || challenge.ValueKind != JsonValueKind.String
                || origin.ValueKind != JsonValueKind.String
            )
            {
                return null;
            }

            var crossOrigin =
                root.TryGetProperty("crossOrigin", out var cross)
                && cross.ValueKind == JsonValueKind.True;
            return new(
                type.GetString()!,
                challenge.GetString()!,
                origin.GetString()!,
                crossOrigin,
                bytes
            );
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public bool Matches(string type, string challenge, PasskeyRelyingParty relyingParty) =>
        Type == type && Challenge == challenge && !CrossOrigin && relyingParty.AllowsOrigin(Origin);
}
