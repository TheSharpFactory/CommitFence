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
    private const string _sharedRules = "{ \"rules\": [ " + ReviewSources.Team010 + " ] }";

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
                File.WriteAllText(sharedFullPath, _sharedRules);
            }

            AddCommits(harness, "old", settings, inTree, ReviewSources.SignOk);
            AddCommits(harness, "new", settings, inTree, ReviewSources.SignBad);
            AddCommits(harness, "off", offSettings, inTree, ReviewSources.SignBad);

            var blocked = harness.Run("review", "--base", "old", "--head", "new");
            var switchedOff = harness.Run("review", "--base", "old", "--head", "off");

            Assert.Equal(ExitCode.Blocked, blocked.ExitCode);
            Assert.Contains("TEAM010", blocked.Output, StringComparison.Ordinal);
            Assert.Contains("Shared rules read from", blocked.Output, StringComparison.Ordinal);
            Assert.Equal(ExitCode.Passed, switchedOff.ExitCode);
        }
    }

    [Fact]
    public void AMissingSharedFileFailsTheReviewWithItsFullPath()
    {
        using(var harness = new ReviewHarness())
        {
            var settings = /*lang=json,strict*/ "{ \"extends\": [\"../team/commitfence.json\"], \"rules\": [] }";

            AddCommits(harness, "old", settings, true, ReviewSources.SignOk);
            AddCommits(harness, "new", settings, true, ReviewSources.SignBad);

            var outcome = harness.Run("review", "--base", "old", "--head", "new");

            Assert.Equal(ExitCode.BadSettingsOrUsage, outcome.ExitCode);
            Assert.Contains(Path.GetFullPath("../team/commitfence.json", harness.RepositoryFolder), outcome.Error, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AReviewNamesTheSharedFilesBeforeItsFirstFinding()
    {
        using(var harness = new ReviewHarness())
        {
            var settings = /*lang=json,strict*/ "{ \"extends\": [\"team/commitfence.json\"], \"rules\": [ { \"id\": \"DROPPED\", \"enabled\": false } ] }";

            AddCommits(harness, "old", settings, true, ReviewSources.SignOk);
            AddCommits(harness, "new", settings, true, ReviewSources.SignBad);

            var outcome = harness.Run("review", "--base", "old", "--head", "new");

            var shared = outcome.Output.IndexOf("Shared rules read from", StringComparison.Ordinal);
            var orphan = outcome.Output.IndexOf("DROPPED", StringComparison.Ordinal);
            var finding = outcome.Output.IndexOf("TEAM010", StringComparison.Ordinal);

            Assert.True(shared >= 0 && shared < orphan && orphan < finding, outcome.Output);
            Assert.Equal(1, outcome.Output.Split("Shared rules read from", StringSplitOptions.None).Length - 1);
        }
    }

    [Fact]
    public void AMissingSharedFileFailsTheReviewAlsoWhenTheChangeTouchesNoSourceFile()
    {
        using(var harness = new ReviewHarness())
        {
            var settings = /*lang=json,strict*/ "{ \"extends\": [\"../team/commitfence.json\"], \"rules\": [] }";

            AddCommits(harness, "old", settings, true, ReviewSources.SignOk);
            harness.Fake.AddCommit("new", new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, ["Core.cs"] = ReviewSources.Class("Core", ReviewSources.SignOk), ["notes.txt"] = "a note" }, ["old"]);

            var outcome = harness.Run("review", "--base", "old", "--head", "new");

            Assert.Equal(ExitCode.BadSettingsOrUsage, outcome.ExitCode);
            Assert.Contains(Path.GetFullPath("../team/commitfence.json", harness.RepositoryFolder), outcome.Error, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AMissingSharedFileIsReportedBeforeANewerVersionRefusalFromAnotherSharedFile()
    {
        using(var harness = new ReviewHarness())
        {
            var settings = /*lang=json,strict*/ "{ \"extends\": [\"missing.json\", \"team/commitfence.json\"], \"rules\": [] }";

            AddCommits(harness, "old", settings, true, ReviewSources.SignOk, /*lang=json,strict*/ "{ \"requires\": \"9.0.0.0\", \"rules\": [] }");
            AddCommits(harness, "new", settings, true, ReviewSources.SignBad, /*lang=json,strict*/ "{ \"requires\": \"9.0.0.0\", \"rules\": [] }");

            var outcome = harness.Run("review", "--base", "old", "--head", "new");

            Assert.Equal(ExitCode.BadSettingsOrUsage, outcome.ExitCode);
            Assert.Contains("missing.json", outcome.Error, StringComparison.Ordinal);
            Assert.DoesNotContain("9.0.0.0", outcome.Output + outcome.Error, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ASharedPathThatCannotBeAPathFailsTheReviewLikeAMissingFile()
    {
        using(var harness = new ReviewHarness())
        {
            var settings = /*lang=json,strict*/ "{ \"extends\": [\"bad\\u0000name.json\"], \"rules\": [] }";

            AddCommits(harness, "old", settings, true, ReviewSources.SignOk);
            AddCommits(harness, "new", settings, true, ReviewSources.SignBad);

            var outcome = harness.Run("review", "--base", "old", "--head", "new");

            Assert.Equal(ExitCode.BadSettingsOrUsage, outcome.ExitCode);
            Assert.Contains("bad", outcome.Error, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ASharedFileThatNeedsANewerProgramRefusesTheReview()
    {
        using(var harness = new ReviewHarness())
        {
            var settings = /*lang=json,strict*/ "{ \"extends\": [\"team/commitfence.json\"], \"rules\": [] }";

            AddCommits(harness, "old", settings, true, ReviewSources.SignOk, /*lang=json,strict*/ "{ \"requires\": \"9.0.0.0\", \"rules\": [] }");
            AddCommits(harness, "new", settings, true, ReviewSources.SignBad, /*lang=json,strict*/ "{ \"requires\": \"9.0.0.0\", \"rules\": [] }");

            var outcome = harness.Run("review", "--base", "old", "--head", "new");

            Assert.Equal(ExitCode.Incomplete, outcome.ExitCode);
            Assert.Contains("9.0.0.0", outcome.Output, StringComparison.Ordinal);
        }
    }

    private static void AddCommits(ReviewHarness harness, string name, string settings, bool inTree, string method, string sharedText = _sharedRules)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal) { ["commitfence.json"] = settings, ["Core.cs"] = ReviewSources.Class("Core", method) };

        if(inTree)
            files["team/commitfence.json"] = sharedText;

        harness.Fake.AddCommit(name, files, name == "old" ? Array.Empty<string>() : ["old"]);
    }
}