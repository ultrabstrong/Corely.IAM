using System.Text;
using Corely.IAM.Extensions;

namespace Corely.IAM.UnitTests.Extensions;

public class StringExtensionsTests
{
    [Theory]
    [InlineData("MY======", "f")]
    [InlineData("MZXW6YTBOI", "foobar")]
    [InlineData("mzxw6ytboi", "foobar")]
    [InlineData("", "")]
    public void FromBase32_DecodesIgnoringPaddingAndCase(string input, string expected)
    {
        Assert.Equal(expected, Encoding.ASCII.GetString(input.FromBase32()));
    }

    private const string RFC7636_VERIFIER = "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk";
    private const string RFC7636_CHALLENGE = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";

    [Fact]
    public void ToPkceS256Challenge_MatchesTheRfc7636Example() =>
        Assert.Equal(RFC7636_CHALLENGE, RFC7636_VERIFIER.ToPkceS256Challenge());

    [Fact]
    public void IsPkceS256VerifierFor_AcceptsTheMatchingVerifier() =>
        Assert.True(RFC7636_VERIFIER.IsPkceS256VerifierFor(RFC7636_CHALLENGE));

    [Fact]
    public void IsPkceS256VerifierFor_RefusesAnotherVerifier() =>
        Assert.False((RFC7636_VERIFIER[..^1] + "Y").IsPkceS256VerifierFor(RFC7636_CHALLENGE));

    [Fact]
    public void IsPkceS256VerifierFor_RefusesTheChallengeItself() =>
        Assert.False(RFC7636_CHALLENGE.IsPkceS256VerifierFor(RFC7636_CHALLENGE));

    [Theory]
    [InlineData(42)]
    [InlineData(129)]
    public void IsPkceS256VerifierFor_RefusesAVerifierOfTheWrongLength(int length)
    {
        var verifier = new string('a', length);

        Assert.False(verifier.IsPkceS256VerifierFor(verifier.ToPkceS256Challenge()));
    }

    [Fact]
    public void IsPkceS256VerifierFor_RefusesCharactersOutsideTheUnreservedSet()
    {
        var verifier = new string('a', 42) + "+";

        Assert.False(verifier.IsPkceS256VerifierFor(verifier.ToPkceS256Challenge()));
    }

    [Fact]
    public void FromBase32_RoundTripsToBase32()
    {
        byte[] bytes = [0, 1, 2, 250, 251, 252, 253, 254, 255, 17];

        Assert.Equal(bytes, bytes.ToBase32().FromBase32());
    }

    [Theory]
    [InlineData("MZ1")]
    [InlineData("MZ8")]
    [InlineData("MZ-")]
    public void FromBase32_Throws_OnCharactersOutsideTheAlphabet(string input)
    {
        Assert.Throws<ArgumentException>(() => input.FromBase32());
    }

    [Theory]
    [InlineData("jane@example.com", "jane")]
    [InlineData("a.b+c@x@y", "a.b+c")]
    [InlineData("@example.com", "@example.com")]
    [InlineData("no-at-sign", "no-at-sign")]
    public void EmailLocalPart_ReturnsTextBeforeTheFirstAt(string email, string expected)
    {
        Assert.Equal(expected, email.EmailLocalPart());
    }

    [Fact]
    public void ToDisplayRecoveryCode_SplitsAfterTheFourthCharacter()
    {
        Assert.Equal("ABCD-EFGH", "ABCDEFGH".ToDisplayRecoveryCode());
    }

    [Theory]
    [InlineData("abcdef", 3, "abc")]
    [InlineData("abc", 3, "abc")]
    [InlineData("ab", 3, "ab")]
    [InlineData("", 3, "")]
    public void Truncated_KeepsAtMostTheMaximumLength(string value, int maxLength, string expected)
    {
        Assert.Equal(expected, value.Truncated(maxLength));
    }

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("", "")]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [InlineData("line\nbreak", "\"line\nbreak\"")]
    [InlineData("=SUM(A1)", "\"'=SUM(A1)\"")]
    [InlineData("@cmd", "\"'@cmd\"")]
    public void CsvField_QuotesAndGuardsWhatASpreadsheetWouldMisread(string value, string expected)
    {
        Assert.Equal(expected, value.CsvField());
    }
}
