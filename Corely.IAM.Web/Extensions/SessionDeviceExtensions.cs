using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;

namespace Corely.IAM.Web.Extensions;

internal static class SessionDeviceExtensions
{
    extension(SessionDevice? device)
    {
        public string Description() =>
            (device?.Browser, device?.OperatingSystem) switch
            {
                ({ } browser, { } system) => $"{browser} on {system}",
                ({ } browser, _) => browser,
                (_, { } system) => system,
                _ => "Unknown device",
            };

        public string Icon() =>
            device?.Type switch
            {
                SessionDeviceType.Mobile => "bi-phone",
                SessionDeviceType.Tablet => "bi-tablet",
                SessionDeviceType.Desktop => "bi-laptop",
                _ => "bi-question-circle",
            };
    }
}
