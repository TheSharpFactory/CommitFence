using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Review;
using CF.Languages.CSharp.Reader;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// What a class says about being written with <c>file</c>, and the rule on its access modifier that leaves such a class out:
/// C# allows it no access modifier, so no person can write one there.
/// </summary>
public sealed class FileLocalClassTests
{
    private static string Source { get; } = """
        namespace Sample;

        file class Helper
        {
        }

        file static class Names
        {
        }

        file sealed partial class Cache
        {
        }

        class Plain
        {
        }
        """;

    private static string ClassRule { get; } = /*lang=json,strict*/ """
        {
            "id": "C-1",
            "language": "csharp",
            "for": "class",
            "severity": "block",
            "title": "A class writes its access modifier",
            "where": { "isFileLocal": false },
            "require": { "writtenAccess": { "not": "none" } }
        }
        """;

    private static readonly string[] _expectedFacts = new string[]
    {
        "Helper: True",
        "Names: True",
        "Cache: True",
        "Plain: False"
    };

    /// <summary>
    /// A class written with <c>file</c>, alone or beside other modifiers, says so; a class written without it does not.
    /// </summary>
    [Fact]
    public void AClassSaysWhetherItIsWrittenWithFile()
    {
        var artifacts = new CSharpCodeReader().Read(new CodeFile("src/Helper.cs", "csharp", Source));
        var facts = new List<string>();

        foreach(var artifact in artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, "class") != 0)
                continue;

            var found = artifact.FindProperty("isFileLocal");

            Assert.NotNull(found);
            facts.Add($"{artifact.FindProperty("name").Value.Text}: {found.Value.Flag}");
        }

        Assert.Equal(_expectedFacts, facts);
    }

    /// <summary>
    /// The rule on a class's access modifier, with the classes written with <c>file</c> left out, reports a class written
    /// without an access and does not cover one written with <c>file</c>.
    /// </summary>
    /// <param name="code">The class that is tried.</param>
    /// <param name="counts">What the rule says of it.</param>
    [Theory]
    [InlineData("class Helper { }", "1 breaks it, 0 follows it, 0 not covered.")]
    [InlineData("file class Helper { }", "0 breaks it, 0 follows it, 1 not covered.")]
    public void AClassWrittenWithFileIsLeftOutOfTheRuleOnAccess(string code, string counts)
    {
        using(var fixture = RulesFixture.Canonical(ClassRule))
        {
            var result = fixture.Commands.RunWithInput(code, "rules", "try", "C-1");

            Assert.Equal(ExitCode.Passed, result.ExitCode);
            Assert.Contains(counts, result.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A rule that asks whether a class is written with <c>file</c> raises <c>requires</c> to 1.0.0.14, the first version
    /// that knows it.
    /// </summary>
    [Fact]
    public void ARuleOnFileLocalClassesAsksForVersion10014()
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {
            var added = fixture.Commands.Run("rules", "add", "R", "--for", "class", "--title", "Rule", "--require", "isFileLocal=false");

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("1.0.0.14", fixture.Settings().Requires);
        }
    }
}