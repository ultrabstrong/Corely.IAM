using System.Text.Json;
using Corely.IAM.Passkeys.Models;

namespace Corely.IAM.Web.Extensions;

internal static class StringExtensions
{
    extension(string? url)
    {
        public string? AsLocalUrl()
        {
            if (string.IsNullOrWhiteSpace(url) || url[0] != '/')
                return null;
            if (url.Length == 1)
                return url;
            if (url[1] == '/' || url[1] == '\\')
                return null;
            return url.Any(char.IsControl) ? null : url;
        }
    }

    extension(string? text)
    {
        public string? TrimmedOrNull() => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        public PasskeyAssertion? ToPasskeyAssertion()
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;

            try
            {
                return JsonSerializer.Deserialize<PasskeyAssertion>(
                    text,
                    JsonSerializerOptions.Web
                );
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    extension(string path)
    {
        public string WithReturnUrl(string? returnUrl) =>
            string.IsNullOrWhiteSpace(returnUrl)
                ? path
                : $"{path}?returnUrl={Uri.EscapeDataString(returnUrl)}";
    }
}
