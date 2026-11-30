using Corely.IAM.Web.Components.Shared;
using Microsoft.JSInterop;
using TestContext = Bunit.TestContext;

namespace Corely.IAM.Web.UnitTests.Components.Shared;

public class RecoveryCodeListTests : TestContext
{
    private static readonly string[] _codes = ["AAAA-BBBB", "CCCC-DDDD"];

    [Fact]
    public void CopyAll_CopiesEveryCode_OneALine()
    {
        var copy = JSInterop.SetupVoid(
            "navigator.clipboard.writeText",
            string.Join(Environment.NewLine, _codes)
        );
        copy.SetVoidResult();
        var cut = Render<RecoveryCodeList>(p => p.Add(x => x.Codes, _codes));

        cut.Find("button").Click();

        copy.VerifyInvoke("navigator.clipboard.writeText");
        Assert.Contains("Copied", cut.Find("button").TextContent);
    }

    [Fact]
    public void CopyAll_SaysToCopyByHand_WhenTheClipboardRefuses()
    {
        JSInterop
            .SetupVoid("navigator.clipboard.writeText", _ => true)
            .SetException(new JSException("denied"));
        var cut = Render<RecoveryCodeList>(p => p.Add(x => x.Codes, _codes));

        cut.Find("button").Click();

        Assert.Contains("Could not copy", cut.Markup);
    }
}
