using System.Net;
using Corely.IAM.Web.Extensions;

namespace Corely.IAM.Web.UnitTests.Extensions;

public class IPAddressExtensionsTests
{
    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8::1", "2001:db8::1")]
    public void DisplayText_ShowsAnIPv4MappedAddressAsIPv4(string address, string expected) =>
        Assert.Equal(expected, IPAddress.Parse(address).DisplayText());
}
