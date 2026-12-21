using CF.Core.Review;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// Checks that a rule on the UI framework project properties is saved as it was added.
/// </summary>
public sealed class ProjectPackagesAndUiTests
{
    /// <summary>Adding a rule that forbids useWPF, useWindowsForms, or useMaui saves that property as a condition.</summary>
    /// <param name="condition">The UI property condition passed to <c>--where</c>.</param>
    /// <param name="property">The property the saved condition names.</param>
    [Theory]
    [InlineData("useWPF=true", "useWPF")]
    [InlineData("useWindowsForms=true", "useWindowsForms")]
    [InlineData("useMaui=true", "useMaui")]
    public void RulesUsingUiProjectPropertiesAreSaved(string condition, string property)
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {
            var added = fixture.Commands.Run("rules", "add", "UI", "--for", "project", "--title", "Warn on UI framework", "--where", condition, "--forbid");
            var rule = Assert.Single(fixture.Settings().Rules);
            var saved = Assert.Single(rule.Where);

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("project", rule.ArtifactType);
            Assert.True(rule.Forbid);
            Assert.Equal(property, saved.PropertyName);
            Assert.True(Assert.Single(saved.ExpectedValues).Flag);
        }
    }
}