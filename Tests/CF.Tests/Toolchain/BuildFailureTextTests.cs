using CF.Languages.CSharp.Toolchain;
using Xunit;

namespace CF.Tests.Toolchain;

/// <summary>
/// How a build that fails counts its errors.
/// </summary>
public sealed class BuildFailureTextTests
{
    /// <summary>The errors are counted in good English and a half that is zero is left out.</summary>
    /// <param name="compileErrors">How many errors the compiler gave.</param>
    /// <param name="ruleErrors">How many findings of rules set to error there are.</param>
    /// <param name="expected">The words the person reads.</param>
    [Theory]
    [InlineData(1, 0, "1 compile error")]
    [InlineData(2, 0, "2 compile errors")]
    [InlineData(0, 1, "1 error of a rule set to error")]
    [InlineData(0, 3, "3 errors of rules set to error")]
    [InlineData(1, 2, "1 compile error and 2 errors of rules set to error")]
    public void ErrorsAreCountedInGoodEnglish(int compileErrors, int ruleErrors, string expected)
    {
        var words = BuildFailureText.Count(compileErrors, ruleErrors);

        Assert.Equal(expected, words);
    }
}