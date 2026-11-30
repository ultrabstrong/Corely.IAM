using Corely.IAM.Passkeys.Models;

namespace Corely.IAM.UnitTests.Passkeys.Models;

public class PasskeyTests
{
    [Fact]
    public void DefaultName_IsPasskeyOne_ForTheFirst() =>
        Assert.Equal("Passkey 1", Passkey.DefaultName([]));

    [Fact]
    public void DefaultName_TakesTheLowestFreeNumber() =>
        Assert.Equal("Passkey 2", Passkey.DefaultName(["Passkey 1", "Passkey 3", "Laptop"]));

    [Fact]
    public void DefaultName_IgnoresCase_WhenCheckingWhatIsTaken() =>
        Assert.Equal("Passkey 2", Passkey.DefaultName(["passkey 1"]));
}
