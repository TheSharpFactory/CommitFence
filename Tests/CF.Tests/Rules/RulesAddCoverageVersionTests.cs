using CF.Core.Review;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>A rule added with a property that a newer coverage introduced records the version that has it.</summary>
public sealed class RulesAddCoverageVersionTests
{
    /// <summary>Adding a rule for constant requirements records the required coverage version.</summary>
    [Fact]
    public void AddingARuleOnNeededAsConstantRequiresTheCoverageVersion()
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {
            var added = fixture.Commands.Run("rules", "add", "R", "--for", "field", "--title", "Rule", "--require", "neededAsConstant=true");

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("1.0.0.8", fixture.Settings().Requires);
        }
    }

    /// <summary>A rule using the new construct properties requires the version that introduced them.</summary>
    [Fact]
    public void AddingARuleOnTheNewConstructPropertiesRequiresTheCoverageVersion()
    {
        foreach(var condition in new string[] { "operandKind=reference", "memberKind=field" })
        {
            using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
            {
                var added = fixture.Commands.Run("rules", "add", "R", "--for", "construct", "--title", "Rule", "--require", condition);

                Assert.Equal(ExitCode.Passed, added.ExitCode);
                Assert.Equal("1.0.0.8", fixture.Settings().Requires);
            }
        }
    }

    /// <summary>A rule using the new usage properties requires the version that introduced them.</summary>
    [Fact]
    public void AddingARuleOnTheNewUsagePropertiesRequiresTheCoverageVersion()
    {
        foreach(var condition in new string[] { "isCall=true", "typeArguments~System.String*", "passedParameterTypes~*Comparer*" })
        {
            using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
            {
                var added = fixture.Commands.Run("rules", "add", "R", "--for", "usage", "--title", "Rule", "--require", condition);

                Assert.Equal(ExitCode.Passed, added.ExitCode);
                Assert.Equal("1.0.0.8", fixture.Settings().Requires);
            }
        }
    }
}