using System;
using System.Collections.Generic;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Tests.Toolchain.Support;
using Xunit;
using ReviewResults = CF.Tests.Review.Support.ReviewResults;

namespace CF.Tests.Toolchain;

/// <summary>
/// What a review keeps of a compile between reviews, and when it uses it: a library that always changes and a consumer
/// of it that does not own a changed file, built by a script that says whether the build skipped the consumer.
/// </summary>
public sealed class ToolchainKeptEvidenceTests
{
    private static string ConsumerUnit { get; } = "Consumer (net9.0)";

    /// <summary>The inputs that can invalidate a kept compile.</summary>
    public static TheoryData<string> ChangesOfTheKey { get; } = new TheoryData<string>
    {
        "a source",
        "a source a target adds before the compile",
        "a reference",
        "an option",
        "a file given to an analyzer",
        "a property the compiler reads",
        "a rule set",
        "the framework",
        "the compiler version",
        "the analyzer version"
    };

    /// <summary>The kinds of damaged evidence and their expected compile counts.</summary>
    public static TheoryData<string, int> EvidenceThatCannotBeUsed { get; } = new TheoryData<string, int>
    {
        { "unreadable log", 2 },
        { "log without its closing entry", 2 },
        { "a kept log whose bytes changed", 2 },
        { "unreadable key", 2 },
        { "a compile that wrote its log somewhere else", 2 },
        { "a manifest cut short", 2 },
        { "failed compile", 1 }
    };

    private static List<string> Summary(IEnumerable<Finding> findings)
    {
        var summary = new List<string>();

        foreach(var finding in findings)
        {
            summary.Add($"{finding.RuleId}@{finding.File}:{finding.Line}");
        }

        StableSort.Sort(summary, string.CompareOrdinal);

        return summary;
    }

    private static List<string> Statuses(IEnumerable<Coverage> coverage)
    {
        var statuses = new List<string>();

        foreach(var entry in coverage)
        {
            statuses.Add($"{entry.What}={entry.Status}");
        }

        StableSort.Sort(statuses, string.CompareOrdinal);

        return statuses;
    }

    /// <summary>A second review reuses evidence for the unchanged dependent.</summary>
    [Fact]
    public void SecondReviewOfUnchangedDependentStartsNoCompileOfIt()
    {
        using(var scenario = new KeptEvidenceScenario())
        {
            var first = scenario.Run("Library/Greeter.cs");

            scenario.Skipped.Add("Consumer");
            scenario.Calls.Clear();

            var second = scenario.Run("Library/Greeter.cs");

            var consumerCall = Assert.Single(ConsumerCalls(scenario.Calls));

            Assert.True(consumerCall.OutputExisted, "the build was not made to compile again");
            Assert.NotEmpty(first.Findings);
            Assert.Equal(Summary(first.Findings), Summary(second.Findings));
            Assert.Equal(Statuses(first.Coverage), Statuses(second.Coverage));
            Assert.Equal(string.Empty, BuildCoverage.SingleNamed(first.Coverage, ConsumerUnit).Reason);
            Assert.Contains("kept", BuildCoverage.SingleNamed(second.Coverage, ConsumerUnit).Reason, StringComparison.Ordinal);
        }
    }

    /// <summary>A change to any part of the evidence key makes the project compile again.</summary>
    /// <param name="change">The build input to change.</param>
    [Theory]
    [MemberData(nameof(ChangesOfTheKey))]
    public void EachPartOfTheKeyMakesTheProjectCompileAgain(string change)
    {
        using(var scenario = new KeptEvidenceScenario())
        {
            scenario.Run("Library/Greeter.cs");
            scenario.Skipped.Add("Consumer");
            scenario.Calls.Clear();
            var fileSystem = scenario.Change(change);

            var second = scenario.Run(fileSystem, "Library/Greeter.cs");

            var consumerCall = LastConsumerCall(scenario.Calls);

            Assert.False(consumerCall.OutputExisted, "the build was made to compile again");
            var entry = ConsumerCoverage(second.Coverage);

            Assert.DoesNotContain("kept", entry.Reason, StringComparison.Ordinal);
            Assert.Equal(CoverageStatus.Failed, entry.Status);
        }
    }

    /// <summary>A review rejects kept evidence when the compile or its records cannot be trusted.</summary>
    /// <param name="damage">How the evidence is damaged.</param>
    /// <param name="consumerBuilds">The expected number of consumer build calls.</param>
    [Theory]
    [MemberData(nameof(EvidenceThatCannotBeUsed))]
    public void KeptEvidenceThatCannotBeTrustedIsNotUsed(string damage, int consumerBuilds)
    {
        using(var scenario = new KeptEvidenceScenario())
        {
            if(string.CompareOrdinal(damage, "failed compile") == 0)
                scenario.Answers["Consumer"] = scenario.CompileError("Consumer/Use.cs");

            scenario.Run("Library/Greeter.cs");
            scenario.Answers.Clear();
            scenario.Skipped.Add("Consumer");
            scenario.Calls.Clear();
            scenario.Damage(damage);
            if(string.CompareOrdinal(damage, "a compile that wrote its log somewhere else") == 0)
                scenario.LogElsewhere.Add("Consumer");

            if(string.CompareOrdinal(damage, "a manifest cut short") == 0)
                scenario.CutShort.Add("Consumer");

            var second = scenario.Run("Library/Greeter.cs");

            Assert.Equal(consumerBuilds, ConsumerCalls(scenario.Calls).Count);
            var entry = BuildCoverage.SingleNamed(second.Coverage, ConsumerUnit);

            Assert.Equal(CoverageStatus.Failed, entry.Status);
            Assert.DoesNotContain("kept", entry.Reason, StringComparison.Ordinal);
            Assert.False(ReviewResults.HasFinding(second.Findings, "IDE0044"));
        }
    }

    /// <summary>A project that owns a changed file compiles even when it has kept evidence.</summary>
    [Fact]
    public void ProjectThatOwnsAChangedFileIsCompiledAlthoughEvidenceIsKept()
    {
        using(var scenario = new KeptEvidenceScenario())
        {
            scenario.Run("Consumer/Use.cs");
            scenario.Calls.Clear();

            var second = scenario.Run("Consumer/Use.cs");

            var consumerCall = Assert.Single(ConsumerCalls(scenario.Calls));

            Assert.False(consumerCall.OutputExisted, "the build was made to compile again");
            var entry = BuildCoverage.SingleNamed(second.Coverage, ConsumerUnit);

            Assert.Equal(CoverageStatus.Reviewed, entry.Status);
            Assert.Equal(string.Empty, entry.Reason);
        }
    }

    private static List<KeptBuildCall> ConsumerCalls(IReadOnlyList<KeptBuildCall> calls)
    {
        var matches = new List<KeptBuildCall>();

        foreach(var call in calls)
        {
            if(string.CompareOrdinal(call.Project, "Consumer") == 0)
                matches.Add(call);
        }

        return matches;
    }

    private static KeptBuildCall LastConsumerCall(List<KeptBuildCall> calls)
    {
        for(var i = calls.Count - 1; i >= 0; i--)
        {
            if(string.CompareOrdinal(calls[i].Project, "Consumer") == 0)
                return calls[i];
        }

        throw new InvalidOperationException("The build never asked to compile Consumer.");
    }

    private static Coverage ConsumerCoverage(IReadOnlyList<Coverage> coverage)
    {
        var matches = new List<Coverage>();

        foreach(var entry in coverage)
        {
            if(entry.What.StartsWith("Consumer", StringComparison.Ordinal))
                matches.Add(entry);
        }

        return Assert.Single(matches);
    }
}