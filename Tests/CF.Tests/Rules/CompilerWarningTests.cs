using CF.Core.Review;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// Checks that a rule on compiler warnings asks for version 1.0.0.8.
/// </summary>
public sealed class CompilerWarningTests
{
    /// <summary>A rule on compiler warnings needs 1.0.0.8.</summary>
    [Fact]
    public void CompilerWarningRuleNeedsVersion1008()
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {
            var added = fixture.Commands.Run("rules", "add", "W1", "--for", "compiler-warning", "--title", "No compiler warnings", "--forbid");

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("1.0.0.8", fixture.Settings().Requires);
        }
    }
}