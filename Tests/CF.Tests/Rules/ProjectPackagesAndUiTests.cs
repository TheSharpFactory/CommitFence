using CF.Core.Review;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// Checks the version a rule on the UI framework project properties asks for.
/// </summary>
public sealed class ProjectPackagesAndUiTests
{
    /// <summary>Rules using useWPF, useWindowsForms, or useMaui require CommitFence 1.0.0.8.</summary>
    /// <param name="condition">The UI property condition passed to <c>--where</c>.</param>
    [Theory]
    [InlineData("useWPF=true")]
    [InlineData("useWindowsForms=true")]
    [InlineData("useMaui=true")]
    public void RulesUsingUiProjectPropertiesAskForVersion1008(string condition)
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {
            var added = fixture.Commands.Run("rules", "add", "UI", "--for", "project", "--title", "Warn on UI framework", "--where", condition, "--forbid");

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("1.0.0.8", fixture.Settings().Requires);
        }
    }
}