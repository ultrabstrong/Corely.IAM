using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Web.Extensions;

namespace Corely.IAM.Web.UnitTests.Extensions;

public class SessionDeviceExtensionsTests
{
    [Theory]
    [InlineData("Chrome", "Windows", "Chrome on Windows")]
    [InlineData("Safari", null, "Safari")]
    [InlineData(null, "iOS", "iOS")]
    [InlineData(null, null, "Unknown device")]
    public void Description_NamesWhatIsKnown(string? browser, string? system, string expected) =>
        Assert.Equal(
            expected,
            new SessionDevice { Browser = browser, OperatingSystem = system }.Description()
        );

    [Fact]
    public void Description_OfNoDevice_IsUnknown() =>
        Assert.Equal("Unknown device", ((SessionDevice?)null).Description());

    [Theory]
    [InlineData(SessionDeviceType.Mobile, "bi-phone")]
    [InlineData(SessionDeviceType.Tablet, "bi-tablet")]
    [InlineData(SessionDeviceType.Desktop, "bi-laptop")]
    [InlineData(SessionDeviceType.Unknown, "bi-question-circle")]
    public void Icon_FollowsTheType(SessionDeviceType type, string expected) =>
        Assert.Equal(expected, new SessionDevice { Type = type }.Icon());
}
