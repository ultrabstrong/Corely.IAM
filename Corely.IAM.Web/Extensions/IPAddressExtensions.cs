using System.Net;

namespace Corely.IAM.Web.Extensions;

internal static class IPAddressExtensions
{
    extension(IPAddress address)
    {
        public string DisplayText() =>
            (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();
    }
}
