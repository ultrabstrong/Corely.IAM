using Corely.IAM.OAuthAuthorizationCodes.Models;

namespace Corely.IAM.Web.Configuration;

public sealed record OAuthNativeClient(
    string ClientId,
    string Name,
    IReadOnlyList<string> RedirectUris
)
{
    public bool Accepts(string? redirectUri)
    {
        if (string.IsNullOrWhiteSpace(redirectUri))
            return false;

        if (RedirectUris.Contains(redirectUri, StringComparer.Ordinal))
            return true;

        return Uri.TryCreate(redirectUri, UriKind.Absolute, out var requested)
            && IsLoopback(requested)
            && RedirectUris.Any(registered =>
                Uri.TryCreate(registered, UriKind.Absolute, out var allowed)
                && IsLoopback(allowed)
                && string.Equals(allowed.Host, requested.Host, StringComparison.Ordinal)
                && string.Equals(
                    allowed.PathAndQuery,
                    requested.PathAndQuery,
                    StringComparison.Ordinal
                )
            );
    }

    public IReadOnlyList<string> Problems()
    {
        List<string> problems = [];
        if (string.IsNullOrWhiteSpace(ClientId))
            problems.Add("A client has no client id");
        else if (ClientId.Length > IssueOAuthAuthorizationCodeRequest.CLIENT_ID_MAX_LENGTH)
            problems.Add(
                $"Client {ClientId}'s id is longer than {IssueOAuthAuthorizationCodeRequest.CLIENT_ID_MAX_LENGTH} characters"
            );
        if (string.IsNullOrWhiteSpace(Name))
            problems.Add($"Client {ClientId} has no name");
        if (RedirectUris.Count == 0)
            problems.Add($"Client {ClientId} has no redirect URI");

        foreach (var redirectUri in RedirectUris)
        {
            if (!IsRegistrable(redirectUri))
                problems.Add(
                    $"Client {ClientId}'s redirect URI {redirectUri} is not an https URL, a reverse domain private use scheme, or a loopback IP address over http"
                );
        }
        return problems;
    }

    private static bool IsRegistrable(string redirectUri)
    {
        if (
            redirectUri.Length > IssueOAuthAuthorizationCodeRequest.REDIRECT_URI_MAX_LENGTH
            || !Uri.TryCreate(redirectUri, UriKind.Absolute, out var uri)
            || !string.IsNullOrEmpty(uri.Fragment)
        )
            return false;

        return uri.Scheme switch
        {
            "https" => true,
            "http" => IsLoopback(uri),
            _ => uri.Scheme.Contains('.'),
        };
    }

    private static bool IsLoopback(Uri uri) =>
        uri.Scheme == "http"
        && uri.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6
        && uri.IsLoopback;
}
