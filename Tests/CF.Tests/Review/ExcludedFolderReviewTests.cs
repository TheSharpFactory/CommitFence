using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The folders a repository's settings leave out of every review: their files are never read or followed, only how many were
/// left out is said, a file reached through a link into one is not judged, and the files beside them are judged as before.
/// </summary>
public sealed class ExcludedFolderReviewTests
{
    private static string Broken { get; } = "namespace Demo;\n\npublic class Broken\n{\n    void M( {\n";

    private static string PushRemote { get; } = "https://example.invalid/origin";

    private readonly List<string> _reads = new List<string>();

    /// <summary>
    /// A whole review reads none of the files of a folder left out, a broken one included, and gives them no coverage and no
    /// count of files of no known language; the sibling's breach is still found.
    /// </summary>
    [Fact]
    public void AWholeReviewNeitherReadsNorReportsAFolderLeftOut()
    {
        using(var harness = CSharpHarness())
        {
            CommitHead(harness, Files(Settings("\"src/Gen\""), new FileText("src/Gen/Broken.cs", Broken), new FileText("src/Gen/notes.txt", "notes\n"), new FileText("README.md", "read me\n")));

            var result = Review(harness, string.Empty);

            Assert.Equal("src/App/A.cs", Assert.Single(result.Findings).File);
            // the settings file and the read-me; the notes in the folder left out are not counted
            Assert.Contains("2 files of no known language were not looked at", result.Summary, StringComparison.Ordinal);
            Assert.Contains(ExcludedNote("2 files"), result.Summary, StringComparison.Ordinal);
            Assert.DoesNotContain("does not parse", result.Summary, StringComparison.Ordinal);
            AssertNothingUnder(result, "src/Gen/");
            Assert.Contains(CoveredPath(result, "src/App/A.cs"), result.Coverage);
            // every line of a whole review is touched, and nothing is read again as text for it
            Assert.Empty(harness.Fake.TextRequests);
        }
    }

    /// <summary>
    /// A whole review of a folder that is left out reads none of its code and is clean.
    /// </summary>
    [Fact]
    public void AnExcludedTargetAloneReadsNothingAndIsClean()
    {
        using(var harness = CSharpHarness())
        {
            CommitHead(harness, Files(Settings("\"src/Gen\""), new FileText("src/Gen/Broken.cs", Broken), new FileText("src/Gen/G.cs", ReviewSources.Class("G", ReviewSources.SignBad))));

            var result = Review(harness, Path.Combine("src", "Gen"));

            Assert.Equal(ReviewOutcome.Clean, result.Outcome);
            Assert.Empty(result.Findings);
            Assert.Empty(result.Coverage);
            Assert.Contains(ExcludedNote("2 files"), result.Summary, StringComparison.Ordinal);
            AssertNothingUnder(result, "src/Gen/");
        }
    }

    /// <summary>
    /// A folder left out at any depth is left out of a narrower whole review too, and the analysis of the folder does not
    /// read it: the broken file in it stops nothing.
    /// </summary>
    [Fact]
    public void AFolderLeftOutAtAnyDepthIsLeftOutOfANarrowerTarget()
    {
        using(var harness = CSharpHarness())
        {
            CommitHead(harness, Files(Settings("\"**/Generated\""), new FileText("src/App/Generated/Broken.cs", Broken), new FileText("src/App/Generated/G.cs", ReviewSources.Class("G", ReviewSources.SignBad))));

            var result = Review(harness, "src");

            Assert.Equal("src/App/A.cs", Assert.Single(result.Findings).File);
            Assert.DoesNotContain("does not parse", result.Summary, StringComparison.Ordinal);
            Assert.DoesNotContain("judged one at a time", result.Summary, StringComparison.Ordinal);
            Assert.Contains(ExcludedNote("2 files"), result.Summary, StringComparison.Ordinal);
            AssertNothingUnder(result, "src/App/Generated/");
        }
    }

    /// <summary>
    /// A file git lists through a link whose real path lies in a folder left out is judged under neither path, and nothing
    /// says it was judged once.
    /// </summary>
    [Fact]
    public void AFileReachedThroughALinkIntoAFolderLeftOutIsNotJudged()
    {
        using(var harness = CSharpHarness())
        {
            var bad = ReviewSources.Class("G", ReviewSources.SignBad);
            var link = Path.Combine(harness.RepositoryFolder, "src", "View");

            CommitHead(harness, Files(Settings("\"src/Gen\""), new FileText("src/Gen/G.cs", bad)));
            Assert.SkipUnless(TestLink.TryFolderLink(link, Path.Combine(harness.RepositoryFolder, "src", "Gen")), "this machine does not let a program make a link to a folder");
            try
            {
                var files = harness.Fake.FilesOf(FakeGit.TreeIdOf("head"));
                var listed = new Dictionary<string, string>(files, StringComparer.Ordinal) { ["src/View/G.cs"] = bad };

                harness.Fake.AddCommit("linked", listed);
                harness.Fake.Name("HEAD", "linked");

                var result = Review(harness, string.Empty);

                Assert.Equal("src/App/A.cs", Assert.Single(result.Findings).File);
                Assert.DoesNotContain(LinkedFiles.JudgedOnceNote, result.Summary, StringComparison.Ordinal);
                // the entry of its own path is counted as left out, the entry through the link apart from it
                Assert.Contains(ExcludedNote("1 file"), result.Summary, StringComparison.Ordinal);
                Assert.Contains("1 file excluded through a link to an excluded folder.", result.Summary, StringComparison.Ordinal);
                AssertNothingUnder(result, "src/Gen/");
                AssertNothingUnder(result, "src/View/");
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// Every review of a change, by command or from a hook, blocks on the changed file beside the folder left out and neither
    /// reads nor reports the breach, the broken file and the notes in it; it says how many it left out.
    /// </summary>
    /// <param name="form">The review of a change under test.</param>
    [Theory]
    [InlineData("--staged")]
    [InlineData("--base")]
    [InlineData("pre-commit")]
    [InlineData("pre-push")]
    public void AReviewOfAChangeLeavesTheFolderOutAndJudgesTheFileBesideIt(string form)
    {
        using(var harness = CSharpHarness())
        {
            var settings = Settings("\"src/Gen\"");
            var before = Files(settings, new FileText("src/Gen/G.cs", ReviewSources.Class("G", ReviewSources.SignOk)));
            var after = Files(settings, new FileText("src/Gen/G.cs", ReviewSources.Class("G", ReviewSources.SignBad)), new FileText("src/Gen/Broken.cs", Broken), new FileText("src/Gen/notes.txt", "notes\n"), new FileText("README.md", "read me\n"));

            before["src/App/A.cs"] = ReviewSources.Class("A", ReviewSources.SignOk);
            CommitChange(harness, before, after);

            var outcome = ReviewChange(harness, form);

            Assert.Equal(ExitCode.Blocked, outcome.ExitCode);
            Assert.Contains("src/App/A.cs(", outcome.Output, StringComparison.Ordinal);
            Assert.Contains("1 of 1 files reviewed: 1 blocking, 0 warning.", outcome.Output, StringComparison.Ordinal);
            Assert.Contains("1 changed file of no known language was not looked at", outcome.Output, StringComparison.Ordinal);
            Assert.Contains(ExcludedNote("3 files"), outcome.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("src/Gen/", outcome.Text, StringComparison.Ordinal);
            AssertNothingReadUnder("src/Gen/");
        }
    }

    /// <summary>
    /// A change to nothing but files in a folder left out is clean and covers no file. The file it deletes there is not counted
    /// as left out.
    /// </summary>
    [Fact]
    public void AChangeInsideAFolderLeftOutAloneIsClean()
    {
        using(var harness = CSharpHarness())
        {
            var settings = Settings("\"src/Gen\"");
            var before = Files(settings, new FileText("src/Gen/Old.cs", ReviewSources.Class("Old", ReviewSources.SignBad)));
            var after = Files(settings, new FileText("src/Gen/Broken.cs", Broken));

            CommitChange(harness, before, after);

            var result = harness.Service().ReviewChanges(harness.RepositoryFolder, ReviewScope.ForRange("before", "after"), null);

            Assert.Equal(ReviewOutcome.Clean, result.Outcome);
            Assert.Empty(result.Findings);
            Assert.Empty(result.Coverage);
            Assert.Contains(ExcludedNote("1 file"), result.Summary, StringComparison.Ordinal);
            AssertNothingUnder(result, "src/Gen/");
        }
    }

    /// <summary>
    /// A change to nothing but rule files names the ones beside the folder left out and only counts the one in it.
    /// </summary>
    /// <param name="retained">The rule file changed beside the folder left out; empty for none.</param>
    [Theory]
    [InlineData("")]
    [InlineData(".editorconfig")]
    [InlineData("src/App/.editorconfig")]
    public void AChangeToRuleFilesAloneNamesOnlyTheOnesNotLeftOut(string retained)
    {
        using(var harness = CSharpHarness())
        {
            var settings = Settings("\"src/Gen\"");
            var after = Files(settings, new FileText("src/Gen/.editorconfig", "[*.cs]\n"));

            if(retained.Length > 0)
                after[retained] = "[*.cs]\n";

            CommitChange(harness, Files(settings), after);

            var result = harness.Service().ReviewChanges(harness.RepositoryFolder, ReviewScope.ForRange("before", "after"), null);

            Assert.Equal(ReviewOutcome.Clean, result.Outcome);
            Assert.Empty(result.Coverage);
            Assert.Contains(ExcludedNote("1 file"), result.Summary, StringComparison.Ordinal);
            Assert.DoesNotContain("src/Gen/", result.Summary, StringComparison.Ordinal);

            if(retained.Length == 0)
            {
                Assert.DoesNotContain("Rule files changed", result.Summary, StringComparison.Ordinal);
            }
            else
            {
                Assert.Contains("Rule files changed: " + retained + ".", result.Summary, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// A changed entry behind a link into a folder left out is not judged, though the path git gives it lies outside the folder.
    /// </summary>
    [Fact]
    public void AChangedFileReachedThroughALinkIntoAFolderLeftOutIsNotJudged()
    {
        using(var harness = CSharpHarness())
        {
            var bad = ReviewSources.Class("G", ReviewSources.SignBad);
            var link = Path.Combine(harness.RepositoryFolder, "src", "View");
            var before = Files(Settings("\"src/Gen\""), new FileText("src/Gen/G.cs", bad));

            CommitHead(harness, before);
            Assert.SkipUnless(TestLink.TryFolderLink(link, Path.Combine(harness.RepositoryFolder, "src", "Gen")), "this machine does not let a program make a link to a folder");
            try
            {
                harness.Fake.AddCommit("linked", new Dictionary<string, string>(before, StringComparer.Ordinal) { ["src/View/G.cs"] = bad }, "head");

                var result = harness.Service().ReviewChanges(harness.RepositoryFolder, ReviewScope.ForRange("head", "linked"), null);

                Assert.Equal(ReviewOutcome.Clean, result.Outcome);
                Assert.Empty(result.Coverage);
                Assert.Contains("1 file excluded through a link to an excluded folder.", result.Summary, StringComparison.Ordinal);
                AssertNothingUnder(result, "src/Gen/");
                AssertNothingUnder(result, "src/View/");
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// Named files in a folder left out are not read, however their path is spelled, and a file named twice is counted once.
    /// The file beside the folder is judged, and so is one outside the repository whose folder has the same name.
    /// </summary>
    [Fact]
    public void NamedFilesInAFolderLeftOutAreNotReadAndTheOthersAreJudged()
    {
        using(var harness = CSharpHarness())
        {
            var outside = Path.Combine(harness.Scratch, "Gen", "Outside.cs");

            CommitHead(harness, Files(Settings("\"**/Gen\""), new FileText("src/Gen/G.cs", ReviewSources.Class("G", ReviewSources.SignBad)), new FileText("src/Gen/Broken.cs", Broken)));
            Directory.CreateDirectory(Path.GetDirectoryName(outside));
            File.WriteAllText(outside, ReviewSources.Class("Outside", ReviewSources.SignBad));

            var mixed = harness.Run("review", "--files", "src/Gen/G.cs", "src/App/../Gen/G.cs", "src/Gen/Broken.cs", "src/App/A.cs", outside);

            Assert.Equal(ExitCode.Blocked, mixed.ExitCode);
            Assert.Contains("src/App/A.cs(", mixed.Output, StringComparison.Ordinal);
            Assert.Contains("Gen/Outside.cs(", mixed.Output, StringComparison.Ordinal);
            Assert.Contains("2 of 2 files reviewed: 2 blocking, 0 warning.", mixed.Output, StringComparison.Ordinal);
            Assert.Contains(ExcludedNote("2 files"), mixed.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("src/Gen/", mixed.Text, StringComparison.Ordinal);

            var alone = harness.Run("review", "--files", "src/Gen/G.cs");

            Assert.Equal(ExitCode.Passed, alone.ExitCode);
            Assert.Contains(ExcludedNote("1 file"), alone.Output, StringComparison.Ordinal);
            AssertNothingReadUnder("src/Gen/");
        }
    }

    /// <summary>
    /// A file named through a link into a folder left out is not read, and is the same file as the one named by its own path.
    /// </summary>
    [Fact]
    public void AFileNamedThroughALinkIntoAFolderLeftOutIsNotRead()
    {
        using(var harness = CSharpHarness())
        {
            var link = Path.Combine(harness.RepositoryFolder, "src", "View");

            CommitHead(harness, Files(Settings("\"src/Gen\""), new FileText("src/Gen/G.cs", ReviewSources.Class("G", ReviewSources.SignBad))));
            Assert.SkipUnless(TestLink.TryFolderLink(link, Path.Combine(harness.RepositoryFolder, "src", "Gen")), "this machine does not let a program make a link to a folder");
            try
            {
                var outcome = harness.Run("review", "--files", "src/View/G.cs", "src/Gen/G.cs", "src/App/A.cs");

                Assert.Equal(ExitCode.Blocked, outcome.ExitCode);
                Assert.Contains("1 of 1 files reviewed: 1 blocking, 0 warning.", outcome.Output, StringComparison.Ordinal);
                Assert.Contains(ExcludedNote("1 file"), outcome.Output, StringComparison.Ordinal);
                AssertNothingReadUnder("src/Gen/");
                AssertNothingReadUnder("src/View/");
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// With no excluded folders a whole review judges every folder as before, the one another repository leaves out included.
    /// </summary>
    [Fact]
    public void AWholeReviewWithNoExcludedFoldersJudgesEveryFolder()
    {
        using(var harness = CSharpHarness())
        {
            CommitHead(harness, Files(ReviewSources.Settings(ReviewSources.Team010), new FileText("src/Gen/G.cs", ReviewSources.Class("G", ReviewSources.SignBad))));

            var result = Review(harness, string.Empty);

            Assert.Equal(2, result.Findings.Count);
            Assert.Contains(CoveredPath(result, "src/Gen/G.cs"), result.Coverage);
            Assert.DoesNotContain("excluded", result.Summary, StringComparison.Ordinal);
        }
    }

    private ReviewHarness CSharpHarness()
    {
        var harness = new ReviewHarness { FileSystem = new ObservedFileSystem(RememberRead, IgnoreText) };

        harness.UseCSharp();

        return harness;
    }

    private void RememberRead(string path)
    {
        _reads.Add(path.Replace('\\', '/'));
    }

    private static void IgnoreText(string path, string text)
    {
    }

    private void AssertNothingReadUnder(string folder)
    {
        foreach(var read in _reads)
        {
            Assert.DoesNotContain("/" + folder, read, StringComparison.OrdinalIgnoreCase);
        }
    }

    private void AssertNothingUnder(ReviewResult result, string folder)
    {
        AssertNothingReadUnder(folder);

        foreach(var finding in result.Findings)
        {
            Assert.False(finding.File != null && finding.File.StartsWith(folder, StringComparison.Ordinal), finding.File);
        }

        foreach(var entry in result.Coverage)
        {
            Assert.False(entry.What.StartsWith(folder, StringComparison.Ordinal), entry.What);
        }
    }

    private static string ExcludedNote(string files)
    {
        return files + " excluded by folder settings.";
    }

    private static Coverage CoveredPath(ReviewResult result, string path)
    {
        foreach(var entry in result.Coverage)
        {
            if(string.CompareOrdinal(entry.What, path) == 0)
                return entry;
        }

        return null;
    }

    private static string Settings(string excluded)
    {
        return "{ \"excludeFolders\": [" + excluded + "], \"rules\": [" + ReviewSources.Team010 + "] }\n";
    }

    /// <summary>
    /// The files of the repository: the settings, the project, a sibling folder with one breach, and the files given.
    /// </summary>
    private static Dictionary<string, string> Files(string settings, params FileText[] files)
    {
        var all = ReviewSources.Project(files);

        all["commitfence.json"] = settings;
        all["src/App/A.cs"] = ReviewSources.Class("A", ReviewSources.SignBad);

        return all;
    }

    /// <summary>
    /// The last commit lists the files, and the working folder holds them: a whole review reads them where they lie.
    /// </summary>
    private static void CommitHead(ReviewHarness harness, Dictionary<string, string> files)
    {
        harness.Fake.AddCommit("head", files);
        harness.Fake.Name("HEAD", "head");

        foreach(var file in files)
        {
            var path = Path.Combine(harness.RepositoryFolder, file.Key);

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, file.Value);
        }
    }

    /// <summary>
    /// One commit after another, the later one staged too and in the working folder; the remote holds the earlier one.
    /// </summary>
    private static void CommitChange(ReviewHarness harness, Dictionary<string, string> before, Dictionary<string, string> after)
    {
        harness.Fake.AddCommit("before", before);
        harness.Fake.AddCommit("after", after, "before");
        harness.Fake.Name("HEAD", "before");
        harness.Fake.StagedTree = FakeGit.TreeIdOf("after");
        harness.Fake.RemoteTips.Add(FakeGit.IdOf("before"));
        harness.WriteCommitToWorkFolder("after");
    }

    private static CommandOutcome ReviewChange(ReviewHarness harness, string form)
    {
        if(string.CompareOrdinal(form, "--base") == 0)
            return harness.Run("review", form, "before", "--head", "after");

        if(string.CompareOrdinal(form, "pre-commit") == 0)
            return harness.Run("review", "--hook", form);

        if(string.CompareOrdinal(form, "pre-push") == 0)
        {
            var pushed = "refs/heads/main " + FakeGit.IdOf("after") + " refs/heads/main " + FakeGit.IdOf("before") + "\n";

            return harness.RunWithInput(new string[] { "review", "--hook", form, "origin", PushRemote }, pushed);
        }

        return harness.Run("review", form);
    }

    private static ReviewResult Review(ReviewHarness harness, string target)
    {
        var path = target.Length == 0 ? string.Empty : Path.Combine(harness.RepositoryFolder, target);

        return harness.Service().ReviewChanges(harness.RepositoryFolder, ReviewScope.ForWholeFolder(path), null);
    }
}