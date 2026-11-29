using System;
using CF.Core.Review;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>Checks the version required by the new layout rules.</summary>
public sealed class LayoutRuleVersionTests
{
    /// <summary>Checks that adding a layout rule writes a minimum version that understands it.</summary>
    /// <param name="type">The artifact type in the rule.</param>
    /// <param name="condition">The required layout property and value.</param>
    [Theory]
    [InlineData("statement", "blankLineBefore=true")]
    [InlineData("file", "lineEndings=lf")]
    public void RulesAddWritesTheLayoutVersionFloor(string type, string condition)
    {
        using(var fixture = new RulesFixture(/*lang=json*/ """{"rules":[]}"""))
        {
            var added = fixture.Commands.Run("rules", "add", "R", "--for", type, "--title", "Rule", "--require", condition);

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("1.0.0.8", fixture.Settings().Requires);
            Assert.Contains("\"requires\": \"1.0.0.8\"", fixture.SettingsText(), StringComparison.Ordinal);
        }
    }
}