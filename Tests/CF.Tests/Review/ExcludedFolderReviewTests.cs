using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The folders a repository's settings leave out of the review of a whole folder: their files are never read, followed or
/// counted, a file reached through a link into one is not judged, the files beside them are judged as before, and every
/// other review still judges them.
/// </summary>
public sealed class ExcludedFolderReviewTests
{
    private static string Broken { get; } = "namespace Demo;\n\npublic class Broken\n{\n    void M( {\n";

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
    /// A review of a change still judges a changed file in a folder the settings leave out: only a whole review leaves it out.
    /// </summary>
    [Fact]
    public void AReviewOfAChangeStillJudgesAFileInAFolderLeftOut()
    {
        using(var harness = CSharpHarness())
        {
            var settings = Settings("\"src/Gen\"");
            var before = Files(settings, new FileText("src/Gen/G.cs", ReviewSources.Class("G", ReviewSources.SignOk)));
            var after = Files(settings, new FileText("src/Gen/G.cs", ReviewSources.Class("G", ReviewSources.SignBad)));

            harness.Fake.AddCommit("before", before);
            harness.Fake.AddCommit("after", after, "before");
            harness.Fake.Name("HEAD", "after");
            harness.WriteCommitToWorkFolder("after");

            var result = Service(harness).ReviewChanges(harness.RepositoryFolder, ReviewScope.ForRange("before", "after"), null);

            Assert.Equal("src/Gen/G.cs", Assert.Single(result.Findings).File);
            Assert.DoesNotContain("excluded", result.Summary, StringComparison.Ordinal);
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

    private void AssertNothingUnder(ReviewResult result, string folder)
    {
        foreach(var read in _reads)
        {
            Assert.DoesNotContain("/" + folder, read, StringComparison.OrdinalIgnoreCase);
        }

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

    private static ReviewResult Review(ReviewHarness harness, string target)
    {
        var path = target.Length == 0 ? string.Empty : Path.Combine(harness.RepositoryFolder, target);

        return Service(harness).ReviewChanges(harness.RepositoryFolder, ReviewScope.ForWholeFolder(path), null);
    }

    /// <summary>
    /// The review as the command line puts it together, over the fake git, with the file system that follows links and keeps
    /// every path the review reads.
    /// </summary>
    private static ReviewService Service(ReviewHarness harness)
    {
        var fileSystem = harness.FileSystem;
        var languages = harness.Languages;
        var settings = new SettingsInTree(fileSystem, new SettingsFile(fileSystem, new SettingsReader(languages)), FixedProduct.ProgramVersion);
        var fileReviewer = new FileReviewer(fileSystem, languages, harness.Analyses);
        var changeSetReview = new ChangeSetReview(new ChangeSetReviewParts
        {
            Languages = languages,
            Settings = settings,
            FileReviewer = fileReviewer,
            Git = harness.Git,
            FileSystem = fileSystem
        });
        var tree = new TreeReview(new TreeReviewParts
        {
            Clock = harness.Clock,
            Git = harness.Git,
            ProgramLock = new NoProgramLock(),
            ChangeResolver = new ChangeResolver(harness.Git, languages, fileSystem),
            ChangeSetReview = changeSetReview
        });

        return new ReviewService(new NamedFilesReview(harness.Clock, settings, fileReviewer, fileSystem), tree, new PushScopeFinder(harness.Git));
    }
}