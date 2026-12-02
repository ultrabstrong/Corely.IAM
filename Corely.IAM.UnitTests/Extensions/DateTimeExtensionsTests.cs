using Corely.IAM.Extensions;

namespace Corely.IAM.UnitTests.Extensions;

public class DateTimeExtensionsTests
{
    [Fact]
    public void UnixSecondsText_CountsSecondsSinceTheEpoch() =>
        Assert.Equal(
            "1000000000",
            new DateTime(2001, 9, 9, 1, 46, 40, DateTimeKind.Utc).UnixSecondsText()
        );

    [Fact]
    public void UnixSecondsText_TreatsAnUnspecifiedTimeAsUtc() =>
        Assert.Equal(
            "1000000000",
            new DateTime(2001, 9, 9, 1, 46, 40, DateTimeKind.Unspecified).UnixSecondsText()
        );
}
