using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;

namespace Corely.IAM.UnitTests.Security.Models;

public class SessionDeviceTests
{
    [Fact]
    public void StoredValue_RoundTrips()
    {
        var device = new SessionDevice
        {
            Browser = "Chrome",
            OperatingSystem = "Windows",
            Type = SessionDeviceType.Desktop,
        };

        Assert.Equal(device, SessionDevice.FromStoredValue(device.ToStoredValue()));
    }

    [Fact]
    public void ToStoredValue_LeavesOutEmptyFields()
    {
        var stored = new SessionDevice { Browser = "Safari" }.ToStoredValue();

        Assert.Contains("\"browser\":\"Safari\"", stored);
        Assert.DoesNotContain("operatingSystem", stored);
    }

    [Fact]
    public void FromStoredValue_IgnoresPropertiesItDoesNotKnow()
    {
        var device = SessionDevice.FromStoredValue(
            "{\"browser\":\"Firefox\",\"appVersion\":\"2.1\",\"type\":\"Mobile\"}"
        );

        Assert.Equal("Firefox", device!.Browser);
        Assert.Equal(SessionDeviceType.Mobile, device.Type);
    }

    [Fact]
    public void FromStoredValue_LeavesMissingFieldsEmpty()
    {
        var device = SessionDevice.FromStoredValue("{}");

        Assert.NotNull(device);
        Assert.Null(device.Browser);
        Assert.Null(device.OperatingSystem);
        Assert.Equal(SessionDeviceType.Unknown, device.Type);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("{\"type\":\"Spaceship\"}")]
    public void FromStoredValue_ReadsNothingFromAnUnreadableValue(string? value) =>
        Assert.Null(SessionDevice.FromStoredValue(value));
}
