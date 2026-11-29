using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Review;
using CF.Languages.CSharp.Reader;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// What a method says about being partial and about having a body, and the rule on access modifiers that needs both:
/// the part of a partial method that holds the body cannot write a modifier that its declaring part does not have.
/// </summary>
public sealed class PartialMethodTests
{
    private static string Source { get; } = """
        namespace Sample;

        public abstract partial class Counter
        {
            public abstract void Reset();

            public void Add()
            {
            }

            partial void OnChanged(int value);

            partial void OnChanged(int value)
            {
            }

            public partial int Read();

            public partial int Read() => 0;
        }
        """;

    private static string Members { get; } = """
        partial class Counter
        {
            void Plain()
            {
            }

            partial void OnChanged(int value);

            partial void OnChanged(int value)
            {
            }
        }
        """;

    private static string AccessRule { get; } = /*lang=json,strict*/ """
        {
            "id": "CR04-1",
            "language": "csharp",
            "for": "method",
            "severity": "block",
            "title": "A method writes its access modifier",
            "where": { "containingType": { "not": "interface" }, "isPartial": false },
            "require": { "writtenAccess": { "not": "none" } }
        }
        """;

    private static string DeclaringPartRule { get; } = /*lang=json,strict*/ """
        {
            "id": "CR04-3",
            "language": "csharp",
            "for": "method",
            "severity": "block",
            "title": "A partial method writes its access modifier where it is declared",
            "where": { "isPartial": true, "hasBody": false },
            "require": { "writtenAccess": { "not": "none" } }
        }
        """;

    private static readonly string[] _expectedFacts = new string[]
    {
        "Reset: partial False, body False",
        "Add: partial False, body True",
        "OnChanged: partial True, body False",
        "OnChanged: partial True, body True",
        "Read: partial True, body False",
        "Read: partial True, body True"
    };

    /// <summary>
    /// A method without a body, a method with one, and both parts of a partial method say what they are; an expression
    /// counts as a body.
    /// </summary>
    [Fact]
    public void AMethodSaysWhetherItIsPartialAndWhetherItHasABody()
    {
        var artifacts = new CSharpCodeReader().Read(new CodeFile("src/Counter.cs", "csharp", Source));
        var facts = new List<string>();

        foreach(var artifact in artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, "method") != 0)
                continue;

            facts.Add($"{Text(artifact, "name")}: partial {Flag(artifact, "isPartial")}, body {Flag(artifact, "hasBody")}");
        }

        Assert.Equal(_expectedFacts, facts);
    }

    /// <summary>
    /// The rule on access modifiers reports a method without one and leaves both parts of a partial method; the rule
    /// for the declaring part reports that part alone. The part with the body is never reported: the compiler makes it
    /// repeat what the declaring part writes.
    /// </summary>
    /// <param name="ruleId">The rule that is tried.</param>
    /// <param name="brokenAt">Where the one method that breaks it starts.</param>
    [Theory]
    [InlineData("CR04-1", "stdin(3,5): breaks it")]
    [InlineData("CR04-3", "stdin(7,5): breaks it")]
    public void OnlyTheDeclaringPartOfAPartialMethodAnswersForItsAccess(string ruleId, string brokenAt)
    {
        using(var fixture = RulesFixture.Canonical(AccessRule, DeclaringPartRule))
        {
            var result = fixture.Commands.RunWithInput(Members, "rules", "try", ruleId);

            Assert.Equal(ExitCode.Passed, result.ExitCode);
            Assert.Contains(brokenAt, result.Output, StringComparison.Ordinal);
            Assert.Contains("1 breaks it, 0 follows it, 2 not covered.", result.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A rule that asks whether a method is partial or has a body raises <c>requires</c> to 1.0.0.9, the first version
    /// that knows both.
    /// </summary>
    /// <param name="condition">The condition passed to <c>--require</c>.</param>
    [Theory]
    [InlineData("isPartial=false")]
    [InlineData("hasBody=true")]
    public void ARuleOnPartialMethodsAsksForVersion1009(string condition)
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {
            var added = fixture.Commands.Run("rules", "add", "R", "--for", "method", "--title", "Rule", "--require", condition);

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("1.0.0.9", fixture.Settings().Requires);
        }
    }

    private static string Text(Artifact artifact, string property)
    {
        var found = artifact.FindProperty(property);

        Assert.NotNull(found);
        return found.Value.Text;
    }

    private static bool Flag(Artifact artifact, string property)
    {
        var found = artifact.FindProperty(property);

        Assert.NotNull(found);
        return found.Value.Flag;
    }
}