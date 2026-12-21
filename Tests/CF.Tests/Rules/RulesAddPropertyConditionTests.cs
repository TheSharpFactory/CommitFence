using System;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>Checks that adding a rule from the command line saves the conditions that were asked for.</summary>
public sealed class RulesAddPropertyConditionTests
{
    /// <summary>
    /// Adding a rule with one requirement saves that property and its comparison.
    /// </summary>
    /// <param name="artifactType">The artifact type in the rule.</param>
    /// <param name="condition">The requirement as typed on the command line.</param>
    /// <param name="property">The property the saved requirement names.</param>
    /// <param name="comparison">The comparison the saved requirement uses.</param>
    [Theory]
    [InlineData("statement", "blankLineBefore=true", "blankLineBefore", Comparison.Is)]
    [InlineData("file", "lineEndings=lf", "lineEndings", Comparison.Is)]
    [InlineData("file", "hasTypeNamedLikeFile=true", "hasTypeNamedLikeFile", Comparison.Is)]
    [InlineData("class", "baseTypes~*JsonSerializerContext*", "baseTypes", Comparison.Matches)]
    [InlineData("field", "neededAsConstant=true", "neededAsConstant", Comparison.Is)]
    [InlineData("construct", "operandKind=reference", "operandKind", Comparison.Is)]
    [InlineData("usage", "passedParameterTypes~*Comparer*", "passedParameterTypes", Comparison.Matches)]
    public void AddingARuleSavesTheRequirement(string artifactType, string condition, string property, Comparison comparison)
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {
            var added = fixture.Commands.Run("rules", "add", "R", "--for", artifactType, "--title", "Rule", "--require", condition);
            var rule = Assert.Single(fixture.Settings().Rules);
            var saved = Assert.Single(rule.Require);

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal(artifactType, rule.ArtifactType);
            Assert.Equal(property, saved.PropertyName);
            Assert.Equal(comparison, saved.Comparison);
            Assert.Equal(condition.AsSpan(property.Length + 1).ToString(), Assert.Single(saved.ExpectedValues).ToString());
        }
    }

    /// <summary>
    /// Adding a rule that forbids compiler warnings saves it for that artifact type as forbidding.
    /// </summary>
    [Fact]
    public void AddingARuleThatForbidsCompilerWarningsSavesIt()
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {
            var added = fixture.Commands.Run("rules", "add", "W1", "--for", "compiler-warning", "--title", "No compiler warnings", "--forbid");
            var rule = Assert.Single(fixture.Settings().Rules);

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("compiler-warning", rule.ArtifactType);
            Assert.True(rule.Forbid);
        }
    }
}