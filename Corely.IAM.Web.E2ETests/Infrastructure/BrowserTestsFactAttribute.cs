using System.Runtime.CompilerServices;

namespace Corely.IAM.Web.E2ETests.Infrastructure;

public sealed class BrowserTestsFactAttribute : FactAttribute
{
    public const string ENABLE_VARIABLE = "CORELY_RUN_BROWSER_TESTS";

    public BrowserTestsFactAttribute(
        [CallerFilePath] string? sourceFilePath = null,
        [CallerLineNumber] int sourceLineNumber = -1
    )
        : base(sourceFilePath, sourceLineNumber)
    {
        if (Environment.GetEnvironmentVariable(ENABLE_VARIABLE) != "1")
            Skip = $"Browser tests run only when {ENABLE_VARIABLE} is 1";
    }
}
