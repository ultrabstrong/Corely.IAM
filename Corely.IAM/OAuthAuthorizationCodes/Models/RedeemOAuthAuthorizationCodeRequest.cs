namespace Corely.IAM.OAuthAuthorizationCodes.Models;

public record RedeemOAuthAuthorizationCodeRequest(
    string Code,
    string OAuthClientId,
    string RedirectUri,
    string CodeVerifier,
    string Issuer,
    string? DeviceId = null
)
{
    internal const int DEVICE_ID_MAX_LENGTH = 128;
    internal const string SESSION_DEVICE_ID_PREFIX = "oauth:";

    internal string? SessionDeviceId() =>
        DeviceId is null ? null : $"{SESSION_DEVICE_ID_PREFIX}{OAuthClientId}:{DeviceId}";
}
