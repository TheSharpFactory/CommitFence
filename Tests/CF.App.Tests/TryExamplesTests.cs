using CF.App.Rules.Page;
using CF.App.Tests.Support;
using CF.Core.Rules;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// Checks that every syntax-based artifact has a Try it example that parses and yields multiple artifacts of its kind,
/// while build-only and project artifacts stay without one.
/// </summary>
public sealed class TryExamplesTests
{
    [Theory]
    [InlineData("if-statement", "\"require\":{\"braces\":false}")]
    [InlineData("method", "\"require\":{\"lines\":{\"atMost\":100}}")]
    [InlineData("class", "\"require\":{\"isPartial\":false}")]
    [InlineData("construct", "\"where\":{\"kind\":\"conditional-access\"},\"forbid\":true")]
    [InlineData("loop", "\"require\":{\"braces\":true}")]
    [InlineData("field", "\"require\":{\"isStatic\":false}")]
    [InlineData("constructor", "\"require\":{\"isStatic\":false}")]
    [InlineData("switch-statement", "\"require\":{\"sections\":{\"atLeast\":1}}")]
    [InlineData("statement", "\"require\":{\"blankLineBefore\":true}")]
    [InlineData("property", "\"require\":{\"setterAccess\":\"none\"}")]
    public void SyntaxArtifactExampleParsesAndYieldsMultipleVerdicts(string artifactType, string conditionJson)
    {
        var words = SentenceWords.Artifact(artifactType);
        var example = TryExamples.For(words);

        Assert.False(string.IsNullOrWhiteSpace(example));

        var settings = "{\"rules\":[{\"id\":\"TRY1\",\"language\":\"csharp\",\"for\":\"" + artifactType + "\",\"severity\":\"block\",\"title\":\"Try example\"," + conditionJson + "}]}";

        using(var host = new RulesHost(settings))
        {
            var result = host.Service.TryRule(host.SettingsPath, "TRY1", example, null);

            Assert.Equal(TryStatus.Tried, result.Status);
            Assert.True(result.Verdicts.Count >= 2, $"Expected at least two '{artifactType}' verdicts in its example, found {result.Verdicts.Count}.");
        }
    }

    [Theory]
    [InlineData("usage")]
    [InlineData("project")]
    [InlineData("solution")]
    [InlineData("compiler-warning")]
    public void BuildAndProjectArtifactsHaveNoPastedCodeExample(string artifactType)
    {
        var words = SentenceWords.Artifact(artifactType);

        Assert.Null(TryExamples.For(words));
    }
}