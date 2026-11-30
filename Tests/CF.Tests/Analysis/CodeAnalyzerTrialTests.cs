using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis;
using CF.Core.Rules;
using CF.Tests.Analysis.Support;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Checks what the library tells of one rule tried on code: a verdict for each artifact of the rule's type.
/// </summary>
public sealed class CodeAnalyzerTrialTests
{
    private static string SmallMethod { get; } = "public void Send(int a, int b) { }";

    private static string SmallStatement { get; } = "public void Add() { var total = 1 + 1; }";

    private static string BigMethod { get; } = "public void Send(int a, int b, int c, int d, int e) { }";

    private static string Lambda { get; } = "System.Func<int, int> twice = value => value * 2;";

    private static string UnknownEnumSwitch { get; } = "class C { void M(K k) { switch(k) { default: break; } } }";

    /// <summary>
    /// Each step of a verdict, in its order: a where condition leaves the artifact out, a property the code cannot tell, a
    /// rule that forbids, a required condition that fails, and one that holds.
    /// </summary>
    [Fact]
    public void AFragmentGetsOneVerdictForEachStepInOrder()
    {
        var leftOut = Only(CodeAnalyzer.JudgeFragment(SmallStatement, Rule("CR08-4")));
        var unknown = Only(CodeAnalyzer.JudgeFragment(UnknownEnumSwitch, Rule("CR16-2")));
        var forbidden = Only(CodeAnalyzer.JudgeFragment(Lambda, Rule("CR15-3")), TryOutcome.BreaksIt);
        var broken = Only(CodeAnalyzer.JudgeFragment(BigMethod, Rule("CR20-1")));
        var kept = Only(CodeAnalyzer.JudgeFragment(SmallMethod, Rule("CR20-1")));

        Assert.Equal(TryOutcome.NotCovered, leftOut.Outcome);
        Assert.Equal("firstAssert is false, the rule looks only at true", leftOut.Reason);
        Assert.Equal(TryOutcome.NotCovered, unknown.Outcome);
        Assert.Equal("governingKind is not known, this code alone does not tell it", unknown.Reason);
        Assert.Equal("the rule forbids this construct", forbidden.Reason);
        Assert.Equal(TryOutcome.BreaksIt, broken.Outcome);
        Assert.Equal("parameterCount is 5, the rule requires that parameterCount is at most 4", broken.Reason);
        Assert.Equal(TryOutcome.FollowsIt, kept.Outcome);
        Assert.Equal("every required condition holds", kept.Reason);
        Assert.Equal(1, broken.Span.StartLine);
    }

    /// <summary>
    /// A file is read as it is, whatever its ending, and a rule on its name is answered; the same rule on a fragment says that
    /// the name is not known.
    /// </summary>
    [Fact]
    public void AFileKnowsItsNameAndAFragmentDoesNot()
    {
        using(var folder = new TestFolder())
        {
            var matching = Path.Combine(folder.Path, "Order.cs");
            var other = Path.Combine(folder.Path, "Order.txt");

            File.WriteAllText(matching, "class Other { }");
            File.WriteAllText(other, "class Order { }");

            var broken = Only(CodeAnalyzer.JudgeFile(matching, Rule("CR22-2")));
            var kept = Only(CodeAnalyzer.JudgeFile(other, Rule("CR22-2")));
            var fragment = Only(CodeAnalyzer.JudgeFragment("class Order { }", Rule("CR22-2")));

            Assert.Equal(TryOutcome.BreaksIt, broken.Outcome);
            Assert.Equal(TryOutcome.FollowsIt, kept.Outcome);
            Assert.Equal(TryOutcome.NotCovered, fragment.Outcome);
            Assert.Contains("is not known, this code alone does not tell it", fragment.Reason, StringComparison.Ordinal);
        }
    }

    private static RuleDefinition Rule(string id)
    {
        return ProductRules.Only(id)[0];
    }

    private static ArtifactVerdict Only(IReadOnlyList<ArtifactVerdict> verdicts)
    {
        return Assert.Single(verdicts);
    }

    private static ArtifactVerdict Only(IReadOnlyList<ArtifactVerdict> verdicts, TryOutcome outcome)
    {
        var single = new List<ArtifactVerdict>();

        foreach(var verdict in verdicts)
        {
            if(verdict.Outcome == outcome)
                single.Add(verdict);
        }

        return Assert.Single(single);
    }
}