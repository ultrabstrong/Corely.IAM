namespace Corely.IAM.Security.Models;

public sealed record RequestOrigin(SessionDevice? Device, string? IpAddress)
{
    public static RequestOrigin None { get; } = new(null, null);
}
