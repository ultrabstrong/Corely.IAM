using Corely.IAM.Security.Enums;
using Corely.IAM.Web.Security;

namespace Corely.IAM.Web.UnitTests.Security;

public class UserAgentTests
{
    public static TheoryData<string, string?, string?, SessionDeviceType> Headers() =>
        new()
        {
            {
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
                "Chrome",
                "Windows",
                SessionDeviceType.Desktop
            },
            {
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0",
                "Edge",
                "Windows",
                SessionDeviceType.Desktop
            },
            {
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:133.0) Gecko/20100101 Firefox/133.0",
                "Firefox",
                "Windows",
                SessionDeviceType.Desktop
            },
            {
                "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Safari/605.1.15",
                "Safari",
                "macOS",
                SessionDeviceType.Desktop
            },
            {
                "Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1",
                "Safari",
                "iOS",
                SessionDeviceType.Mobile
            },
            {
                "Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) CriOS/131.0.6778.73 Mobile/15E148 Safari/604.1",
                "Chrome",
                "iOS",
                SessionDeviceType.Mobile
            },
            {
                "Mozilla/5.0 (iPad; CPU OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1",
                "Safari",
                "iPadOS",
                SessionDeviceType.Tablet
            },
            {
                "Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36",
                "Chrome",
                "Android",
                SessionDeviceType.Mobile
            },
            {
                "Mozilla/5.0 (Linux; Android 14; SM-X710) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
                "Chrome",
                "Android",
                SessionDeviceType.Tablet
            },
            {
                "Mozilla/5.0 (X11; CrOS x86_64 14541.0.0) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
                "Chrome",
                "ChromeOS",
                SessionDeviceType.Desktop
            },
            {
                "Mozilla/5.0 (X11; Linux x86_64; rv:133.0) Gecko/20100101 Firefox/133.0",
                "Firefox",
                "Linux",
                SessionDeviceType.Desktop
            },
            {
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 OPR/115.0.0.0",
                "Opera",
                "Windows",
                SessionDeviceType.Desktop
            },
        };

    [Theory]
    [MemberData(nameof(Headers))]
    public void Device_ReadsTheBrowserAndSystem(
        string header,
        string? browser,
        string? operatingSystem,
        SessionDeviceType type
    )
    {
        var device = new UserAgent(header).Device;

        Assert.NotNull(device);
        Assert.Equal(browser, device.Browser);
        Assert.Equal(operatingSystem, device.OperatingSystem);
        Assert.Equal(type, device.Type);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("okhttp/4.12.0")]
    [InlineData("curl/8.5.0")]
    public void Device_IsNone_WhenNothingIsRecognized(string? header) =>
        Assert.Null(new UserAgent(header).Device);

    [Fact]
    public void Device_KeepsWhatItRecognizes_FromAnUnknownBrowser()
    {
        var device = new UserAgent("SomeBot/1.0 (Windows NT 10.0)").Device;

        Assert.Null(device!.Browser);
        Assert.Equal("Windows", device.OperatingSystem);
    }
}
