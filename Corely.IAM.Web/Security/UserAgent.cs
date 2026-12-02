using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;

namespace Corely.IAM.Web.Security;

internal sealed record UserAgent(string? Header)
{
    public SessionDevice? Device
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Header))
                return null;

            var (operatingSystem, type) = System;
            var browser = Browser;
            return browser is null && operatingSystem is null
                ? null
                : new SessionDevice
                {
                    Browser = browser,
                    OperatingSystem = operatingSystem,
                    Type = type,
                };
        }
    }

    private string? Browser =>
        Has("Edg/") || Has("EdgA/") || Has("EdgiOS/") ? "Edge"
        : Has("OPR/") || Has("Opera") ? "Opera"
        : Has("Firefox/") || Has("FxiOS/") ? "Firefox"
        : Has("CriOS/") || Has("Chrome/") ? "Chrome"
        : Has("Safari/") && Has("Version/") ? "Safari"
        : null;

    private (string? OperatingSystem, SessionDeviceType Type) System =>
        Has("iPad") ? ("iPadOS", SessionDeviceType.Tablet)
        : Has("iPhone") || Has("iPod") ? ("iOS", SessionDeviceType.Mobile)
        : Has("Android")
            ? ("Android", Has("Mobile") ? SessionDeviceType.Mobile : SessionDeviceType.Tablet)
        : Has("CrOS") ? ("ChromeOS", SessionDeviceType.Desktop)
        : Has("Windows NT") ? ("Windows", SessionDeviceType.Desktop)
        : Has("Macintosh") || Has("Mac OS X") ? ("macOS", SessionDeviceType.Desktop)
        : Has("Linux") ? ("Linux", SessionDeviceType.Desktop)
        : (null, SessionDeviceType.Unknown);

    private bool Has(string token) => Header!.Contains(token, StringComparison.Ordinal);
}
