using System.Text.Json;
using System.Text.Json.Serialization;
using Corely.IAM.Security.Enums;

namespace Corely.IAM.Security.Models;

public sealed record SessionDevice
{
    internal const int FIELD_MAX_LENGTH = 50;
    internal const int STORED_MAX_LENGTH = 500;

    private static readonly JsonSerializerOptions _storedValueOptions = new(
        JsonSerializerDefaults.Web
    )
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    public string? Browser { get; init; }
    public string? OperatingSystem { get; init; }
    public SessionDeviceType Type { get; init; } = SessionDeviceType.Unknown;

    internal string ToStoredValue() => JsonSerializer.Serialize(this, _storedValueOptions);

    internal static SessionDevice? FromStoredValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        try
        {
            return JsonSerializer.Deserialize<SessionDevice>(value, _storedValueOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
