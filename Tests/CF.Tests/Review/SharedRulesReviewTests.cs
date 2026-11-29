using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Review;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// A review of a commit whose commitfence.json extends a shared rule file: the file is found in the private copy of the
/// tree, in a sibling folder of the repository or in a submodule, and a file that cannot be used fails the review.
/// </summary>
public sealed class SharedRulesReviewTests
{
    private static string SharedRules { get; } = "{ \"rules\": [ " + ReviewSources.Team010 + " ] }";
    private static readonly string[] _oldParents = new string[] { "old" };

    /// <summary>
    /// Reviews resolve extended shared rule files both inside the reviewed tree and in a sibling repository folder.
    /// </summary>
    /// <param name="inTree">True when the shared rules file is inside the tree; false when it sits beside the repository.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AReviewFindsTheSharedFileInTheTreeOrBesideTheRepository(bool inTree)
    {
        using(var harness = new ReviewHarness())
        {
            var path = inTree ? "team/commitfence.json" : "../team/commitfence.json";
            var settings = $"{{ \"extends\": [\"{path}\"], \"rules\": [] }}";
            var offSettings = $"{{ \"extends\": [\"{path}\"], \"rules\": [ {{ \"id\": \"TEAM010\", \"enabled\": false }} ] }}";
            var sharedFullPath = inTree ? null : Path.GetFullPath("../team/commitfence.json", harness.RepositoryFolder);

            if(!inTree)
            {
                // the private copy sits deeper than the repository, so that only the repository's own folder reaches the sibling
                harness.Snapshots = new FakeSnapshots(harness.Fake, Path.Combine(harness.Scratch, "copies", "tree"));
                Directory.CreateDirectory(Path.GetDirectoryName(sharedFullPath));
                File.WriteAllText(sharedFullPath, SharedRules);
            }

            AddCommits(harness, new SharedRulesCommitRequest { Name = "old", Settings = settings, InTree = inTree, Method = ReviewSources.SignOk, SharedText = SharedRules });
            AddCommits(harness, new SharedRulesCommitRequest { Name = "new", Settings = settings, InTree = inTree, Method = ReviewSources.SignBad, SharedText = SharedRules });
            AddCommits(harness, new SharedRulesCommitRequest { Name = "off", Settings = offSettings, InTree = inTree, Method = ReviewSources.SignBad, SharedText = SharedRules });

            var blocked = harness.Run("review", "--base", "old", "--head", "new");
            var switchedOff = harness.Run("review", "--base", "old", "--head", "off");

            Assert.Equal(ExitCode.Blocked, blocked.ExitCode);
            Assert.Contains("TEAM010", blocked.Output, StringComparison.Ordinal);
            Assert.Contains("Shared rules read from", blocked.Output, StringComparison.Ordinal);
            Assert.Equal(ExitCode.Passed, switchedOff.ExitCode);
        }
    }

    /// <summary>
    /// Missing extended rule files fail the review with <see cref="ExitCode.BadSettingsOrUsage"/> and print the resolved path.
    /// </summary>
    [Fact]
    public void AMissingSharedFileFailsTheReviewWithItsFullPath()
    {
        using(var harness = new ReviewHarness())
        {
            var settings = /*lang=json,strict*/ "{ \"extends\": [\"../team/commitfence.json\"], \"rules\": [] }";

            AddCommits(harness, new SharedRulesCommitRequest { Name = "old", Settings = settings, InTree = true, Method = ReviewSources.SignOk, SharedText = SharedRules });
            AddCommits(harness, new SharedRulesCommitRequest { Name = "new", Settings = settings, InTree = true, Method = ReviewSources.SignBad, SharedText = SharedRules });

            var outcome = harness.Run("review", "--base", "old", "--head", "new");

            Assert.Equal(ExitCode.BadSettingsOrUsage, outcome.ExitCode);
            Assert.Contains(Path.GetFullPath("../team/commitfence.json", harness.RepositoryFolder), outcome.Error, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Shared rule source notices are printed once before orphan warnings and rule findings.
    /// </summary>
    [Fact]
    public void AReviewNamesTheSharedFilesBeforeItsFirstFinding()
    {
        using(var harness = new ReviewHarness())
        {
            var settings = /*lang=json,strict*/ "{ \"extends\": [\"team/commitfence.json\"], \"rules\": [ { \"id\": \"DROPPED\", \"enabled\": false } ] }";

            AddCommits(harness, new SharedRulesCommitRequest { Name = "old", Settings = settings, InTree = true, Method = ReviewSources.SignOk, SharedText = SharedRules });
            AddCommits(harness, new SharedRulesCommitRequest { Name = "new", Settings = settings, InTree = true, Method = ReviewSources.SignBad, SharedText = SharedRules });

            var outcome = harness.Run("review", "--base", "old", "--head", "new");
            var output = outcome.Output.AsSpan();
            var shared = output.IndexOf("Shared rules read from", StringComparison.Ordinal);
            var orphan = output.IndexOf("DROPPED", StringComparison.Ordinal);
            var finding = output.IndexOf("TEAM010", StringComparison.Ordinal);

            Assert.True(shared >= 0 && shared < orphan && orphan < finding, outcome.Output);
            Assert.Equal(1, CountOccurrences(output, "Shared rules read from"));
        }
    }

    /// <summary>
    /// A missing shared rule file still fails the review when a commit modifies only non-source files.
    /// </summary>
    [Fact]
    public void AMissingSharedFileFailsTheReviewAlsoWhenTheChangeTouchesNoSourceFile()
    {
        using(var harness = new ReviewHarness())
        {
            var settings = /*lang=json,strict*/ "{ \"extends\": [\"../team/commitfence.json\"], \"rules\": [] }";

            AddCommits(harness, new SharedRulesCommitRequest { Name = "old", Settings = settings, InTree = true, Method = ReviewSources.SignOk, SharedText = SharedRules });
            harness.Fake.AddCommit("new", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, ["Core.cs"] = ReviewSources.Class("Core", ReviewSources.SignOk), ["notes.txt"] = "a note" }, _oldParents);

            var outcome = harness.Run("review", "--base", "old", "--head", "new");

            Assert.Equal(ExitCode.BadSettingsOrUsage, outcome.ExitCode);
            Assert.Contains(Path.GetFullPath("../team/commitfence.json", harness.RepositoryFolder), outcome.Error, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A missing extended file is reported as a settings error before any <c>requires</c> refusal from another shared file.
    /// </summary>
    [Fact]
    public void AMissingSharedFileIsReportedBeforeANewerVersionRefusalFromAnotherSharedFile()
    {
        using(var harness = new ReviewHarness())
        {
            var settings = /*lang=json,strict*/ "{ \"extends\": [\"missing.json\", \"team/commitfence.json\"], \"rules\": [] }";
            var newerShared = /*lang=json,strict*/ "{ \"requires\": \"9.0.0.0\", \"rules\": [] }";

            AddCommits(harness, new SharedRulesCommitRequest { Name = "old", Settings = settings, InTree = true, Method = ReviewSources.SignOk, SharedText = newerShared });
            AddCommits(harness, new SharedRulesCommitRequest { Name = "new", Settings = settings, InTree = true, Method = ReviewSources.SignBad, SharedText = newerShared });

            var outcome = harness.Run("review", "--base", "old", "--head", "new");

            Assert.Equal(ExitCode.BadSettingsOrUsage, outcome.ExitCode);
            Assert.Contains("missing.json", outcome.Error, StringComparison.Ordinal);
            Assert.DoesNotContain("9.0.0.0", outcome.Output + outcome.Error, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Invalid characters in an <c>extends</c> path fail the review as bad settings just like a missing file.
    /// </summary>
    [Fact]
    public void ASharedPathThatCannotBeAPathFailsTheReviewLikeAMissingFile()
    {
        using(var harness = new ReviewHarness())
        {
            var settings = /*lang=json,strict*/ "{ \"extends\": [\"bad\\u0000name.json\"], \"rules\": [] }";

            AddCommits(harness, new SharedRulesCommitRequest { Name = "old", Settings = settings, InTree = true, Method = ReviewSources.SignOk, SharedText = SharedRules });
            AddCommits(harness, new SharedRulesCommitRequest { Name = "new", Settings = settings, InTree = true, Method = ReviewSources.SignBad, SharedText = SharedRules });

            var outcome = harness.Run("review", "--base", "old", "--head", "new");

            Assert.Equal(ExitCode.BadSettingsOrUsage, outcome.ExitCode);
            Assert.Contains("bad", outcome.Error, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// An extended shared rule file whose <c>requires</c> version exceeds the running program marks the review incomplete.
    /// </summary>
    [Fact]
    public void ASharedFileThatNeedsANewerProgramRefusesTheReview()
    {
        using(var harness = new ReviewHarness())
        {
            var settings = /*lang=json,strict*/ "{ \"extends\": [\"team/commitfence.json\"], \"rules\": [] }";
            var newerShared = /*lang=json,strict*/ "{ \"requires\": \"9.0.0.0\", \"rules\": [] }";

            AddCommits(harness, new SharedRulesCommitRequest { Name = "old", Settings = settings, InTree = true, Method = ReviewSources.SignOk, SharedText = newerShared });
            AddCommits(harness, new SharedRulesCommitRequest { Name = "new", Settings = settings, InTree = true, Method = ReviewSources.SignBad, SharedText = newerShared });

            var outcome = harness.Run("review", "--base", "old", "--head", "new");

            Assert.Equal(ExitCode.Incomplete, outcome.ExitCode);
            Assert.Contains("9.0.0.0", outcome.Output, StringComparison.Ordinal);
        }
    }

    private static int CountOccurrences(ReadOnlySpan<char> text, string marker)
    {
        var count = 0;
        var remaining = text;

        while(true)
        {
            var found = remaining.IndexOf(marker, StringComparison.Ordinal);

            if(found < 0)
                return count;

            count++;
            remaining = remaining.Slice(found + marker.Length);
        }
    }

    private static void AddCommits(ReviewHarness harness, SharedRulesCommitRequest request)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = request.Settings, ["Core.cs"] = ReviewSources.Class("Core", request.Method) };

        if(request.InTree)
            files["team/commitfence.json"] = request.SharedText;

        var parents = string.CompareOrdinal(request.Name, "old") == 0 ? Array.Empty<string>() : _oldParents;

        harness.Fake.AddCommit(request.Name, files, parents);
    }
}