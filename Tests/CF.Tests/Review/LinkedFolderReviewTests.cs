using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using CF.Adapters.Git;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CF.Languages.CSharp;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// A review of a repository with a folder reached through a link: a file behind a link that ends inside is judged once,
/// a file behind a link that leads outside is never opened and is said as not judged, and a whole review named from a
/// folder reached through a link reviews the repository. Git for Windows tracks the files under a junction; git on Linux
/// and macOS tracks a symbolic link as one entry and no file under it, so the tests of files tracked under a link run on
/// Windows only.
/// </summary>
public sealed class LinkedFolderReviewTests
{
    private static string TrackedUnderALink { get; } = "only Git for Windows tracks the files under a link to a folder (a junction)";

    private static string NoFolderLink { get; } = "this machine does not let a program make a link to a folder";

    /// <summary>
    /// The real folder and a junction to it, both staged with the same content: the file is judged once, under its own
    /// path, and the review says so.
    /// </summary>
    [Fact]
    public void AFileStagedUnderALinkInsideAndUnderItsOwnPathIsJudgedOnce()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), TrackedUnderALink);
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("inside");
            var link = Path.Combine(repository.Folder, "jin");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("lib/L.cs", ReviewSources.Class("L", ReviewSources.SignOk)));
            Assert.True(TestLink.TryFolderLink(link, Path.Combine(repository.Folder, "lib")), NoFolderLink);
            try
            {
                repository.Commit("a clean file, twice");
                repository.Write("lib/L.cs", ReviewSources.Class("L", ReviewSources.SignBad));
                repository.Git("add", "-A");
                Assert.Contains("jin/L.cs", repository.Git("diff", "--cached", "--name-only"), StringComparison.Ordinal);

                var result = new LinkedReview(sandbox).Run(repository.Folder, ReviewScope.ForStaged());

                Assert.Equal("lib/L.cs", Assert.Single(result.Findings).File);
                Assert.Contains(LinkedFiles.JudgedOnceNote, result.Summary, StringComparison.Ordinal);
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// An entry behind a link inside is judged as its own entry when the entry of its own path does not judge the same
    /// thing: staged alone, or staged with other content than the real path's entry. No code passes unjudged.
    /// </summary>
    [Fact]
    public void AnEntryBehindALinkInsideIsJudgedWhenItsOwnPathDoesNotCoverIt()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), TrackedUnderALink);
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("alone");
            var link = Path.Combine(repository.Folder, "jin");
            var review = new LinkedReview(sandbox);

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("lib/L.cs", ReviewSources.Class("L", ReviewSources.SignOk)));
            Assert.True(TestLink.TryFolderLink(link, Path.Combine(repository.Folder, "lib")), NoFolderLink);
            try
            {
                repository.Commit("a clean file, twice");

                // only the entry behind the link is staged
                repository.Write("lib/L.cs", ReviewSources.Class("L", ReviewSources.SignBad));
                repository.Git("add", "jin/L.cs");

                var alone = review.Run(repository.Folder, ReviewScope.ForStaged());

                Assert.Equal("jin/L.cs", Assert.Single(alone.Findings).File);
                Assert.DoesNotContain(LinkedFiles.JudgedOnceNote, alone.Summary, StringComparison.Ordinal);

                // both entries are staged, each with its own content
                repository.Write("lib/L.cs", ReviewSources.Class("L", ReviewSources.Add, ReviewSources.SignBad));
                repository.Git("add", "lib/L.cs");

                var different = review.Run(repository.Folder, ReviewScope.ForStaged());
                var files = new List<string>();

                foreach(var finding in different.Findings)
                {
                    files.Add(finding.File);
                }

                files.Sort(StringComparer.Ordinal);
                Assert.Equal(new string[] { "jin/L.cs", "lib/L.cs" }, files);
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// A file tracked under a junction that leads outside the repository is said as not judged, in a staged review and in a
    /// review of the whole repository, the other files are judged, and the file outside is never opened.
    /// </summary>
    [Fact]
    public void AFileBehindALinkThatLeadsOutsideIsNeverOpened()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), TrackedUnderALink);
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("outside");
            var outside = Path.Combine(sandbox.Root, "outside");
            var link = Path.Combine(repository.Folder, "jout");
            var expected = "not judged: it lies behind the link jout, which leads outside the folder under review";

            Directory.CreateDirectory(outside);
            File.WriteAllText(Path.Combine(outside, "O.cs"), ReviewSources.Class("O", ReviewSources.SignBad));
            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("src/A.cs", ReviewSources.Class("A", ReviewSources.SignBad)));
            Assert.True(TestLink.TryFolderLink(link, outside), NoFolderLink);
            try
            {
                var review = new LinkedReview(sandbox);

                repository.Git("add", "-A");
                Assert.Contains("jout/O.cs", repository.Git("diff", "--cached", "--name-only"), StringComparison.Ordinal);

                var staged = review.Run(repository.Folder, ReviewScope.ForStaged());

                repository.Git("commit", "-q", "-m", "a file outside, tracked under a junction");

                var whole = review.Run(repository.Folder, ReviewScope.ForWholeFolder(string.Empty));

                foreach(var result in new ReviewResult[] { staged, whole })
                {
                    var coverage = CoverageOf(result, "jout/O.cs");

                    Assert.Equal("src/A.cs", Assert.Single(result.Findings).File);
                    Assert.Equal(CoverageStatus.Failed, coverage.Status);
                    Assert.Equal(expected, coverage.Reason);
                }

                Assert.Empty(review.ReadsOf("O.cs"));
                Assert.NotEmpty(review.ReadsOf("A.cs"));
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// <c>review --all .</c> from a folder reached through a link reviews the repository that folder is.
    /// </summary>
    [Fact]
    public void AWholeReviewFromAFolderReachedThroughALinkReviewsTheRepository()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("reached");
            var via = Path.Combine(sandbox.Root, "via");
            var breach = ReviewSources.Class("A", ReviewSources.SignBad);

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("src/A.cs", breach));
            repository.Commit("a breach");
            if(!TestLink.TryFolderLink(via, repository.Folder))
                Assert.Skip(NoFolderLink);

            try
            {
                var review = sandbox.RunProgram(via, "review", "--all", ".");

                Assert.True(review.ExitCode == 1, "the review said: " + review.Output + review.Error);
                Assert.Contains($"src/A.cs({ReviewSources.LineOf(breach, "if(x > 0)")},", review.Output, StringComparison.Ordinal);
                Assert.DoesNotContain("outside the repository", review.Output + review.Error, StringComparison.Ordinal);
            }
            finally
            {
                TestLink.Remove(via);
            }
        }
    }

    /// <summary>
    /// <c>review --files</c> names a file once under its own path when it is named also through a link inside the folder of
    /// the settings file, and says a file behind a link that leads outside as not judged, without opening it.
    /// </summary>
    [Fact]
    public void NamedFilesBehindLinksAreJudgedOnceAndNeverOutside()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("named");
            var outside = Path.Combine(sandbox.Root, "outside");
            var inside = Path.Combine(repository.Folder, "jin");
            var leading = Path.Combine(repository.Folder, "jout");

            Directory.CreateDirectory(outside);
            File.WriteAllText(Path.Combine(outside, "O.cs"), ReviewSources.Class("O", ReviewSources.SignBad));
            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("lib/L.cs", ReviewSources.Class("L", ReviewSources.SignBad)));
            if(!TestLink.TryFolderLink(inside, Path.Combine(repository.Folder, "lib")) || !TestLink.TryFolderLink(leading, outside))
            {
                TestLink.Remove(inside);
                Assert.Skip(NoFolderLink);
            }

            try
            {
                var review = new LinkedReview(sandbox);
                var files = new List<FileToReview>
                {
                    new FileToReview("jin/L.cs", Path.Combine(inside, "L.cs")),
                    new FileToReview("lib/L.cs", Path.Combine(repository.Folder, "lib", "L.cs")),
                    new FileToReview("jout/O.cs", Path.Combine(leading, "O.cs"))
                };

                var result = review.Files(Path.Combine(repository.Folder, "commitfence.json"), files);

                Assert.Equal("lib/L.cs", Assert.Single(result.Findings).File);
                Assert.Contains(LinkedFiles.JudgedOnceNote, result.Summary, StringComparison.Ordinal);
                Assert.Equal("not judged: it lies behind the link jout, which leads outside the folder under review", CoverageOf(result, "jout/O.cs").Reason);
                Assert.Single(review.ReadsOf("L.cs"));
                Assert.Empty(review.ReadsOf("O.cs"));
            }
            finally
            {
                TestLink.Remove(inside);
                TestLink.Remove(leading);
            }
        }
    }

    /// <summary>
    /// A whole review of a repository that tracks a file only behind a link that ends inside, its real folder ignored: the
    /// file is judged once, under its real path, and the review does not pass.
    /// </summary>
    [Fact]
    public void AWholeReviewJudgesAFileTrackedOnlyBehindALinkUnderItsRealPath()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), TrackedUnderALink);
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("only");
            var link = Path.Combine(repository.Folder, "jin");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("lib/L.cs", ReviewSources.Class("L", ReviewSources.SignBad)));
            repository.Write(".gitignore", "bin/\nobj/\nlib/\n");
            Assert.True(TestLink.TryFolderLink(link, Path.Combine(repository.Folder, "lib")), NoFolderLink);
            try
            {
                repository.Commit("a file tracked only behind a link");

                var tracked = repository.Git("ls-files");

                Assert.Contains("jin/L.cs", tracked, StringComparison.Ordinal);
                Assert.DoesNotContain("lib/L.cs", tracked, StringComparison.Ordinal);

                var result = new LinkedReview(sandbox).Run(repository.Folder, ReviewScope.ForWholeFolder(string.Empty));

                Assert.Equal("lib/L.cs", Assert.Single(result.Findings).File);
                Assert.Equal(CoverageStatus.Reviewed, CoverageOf(result, "lib/L.cs").Status);
                Assert.False(HasCoverage(result, "jin/L.cs"), "the entry behind the link is counted on its own");
                Assert.Equal(ExitCode.Blocked, result.ExitCode);
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// A whole review reads the working folder, where an entry behind a link inside and the entry of its real path are one
    /// file, even when the last commit holds them with different content: the finding is reported once, under the real path,
    /// and the entry behind the link is not counted as reviewed.
    /// </summary>
    [Fact]
    public void AWholeReviewOfTwoEntriesThatDifferInTheLastCommitReportsTheFindingOnce()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), TrackedUnderALink);
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("differ");
            var link = Path.Combine(repository.Folder, "jin");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("lib/L.cs", ReviewSources.Class("L", ReviewSources.SignOk)));
            Assert.True(TestLink.TryFolderLink(link, Path.Combine(repository.Folder, "lib")), NoFolderLink);
            try
            {
                repository.Git("add", "-A");
                repository.Write("lib/L.cs", ReviewSources.Class("L", ReviewSources.SignBad));
                repository.Git("add", "jin/L.cs");
                repository.Git("commit", "-q", "-m", "one file, committed twice with different content");
                Assert.NotEqual(repository.Git("rev-parse", "HEAD:lib/L.cs"), repository.Git("rev-parse", "HEAD:jin/L.cs"));

                var result = new LinkedReview(sandbox).Run(repository.Folder, ReviewScope.ForWholeFolder(string.Empty));

                Assert.Equal("lib/L.cs", Assert.Single(result.Findings).File);
                Assert.False(HasCoverage(result, "jin/L.cs"), "the entry behind the link is counted on its own");
                Assert.Contains(LinkedFiles.JudgedOnceNote, result.Summary, StringComparison.Ordinal);
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    /// <summary>
    /// A file behind a link whose target folder was removed is said as not judged, with its sentence, and nothing behind the
    /// link is opened.
    /// </summary>
    [Fact]
    public void AFileBehindALinkWhoseTargetWasRemovedIsNotJudgedAndNotOpened()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("dead");
            var target = Path.Combine(repository.Folder, "gen");
            var link = Path.Combine(repository.Folder, "jdead");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("gen/G.cs", ReviewSources.Class("G", ReviewSources.SignBad)));
            if(!TestLink.TryFolderLink(link, target))
                Assert.Skip(NoFolderLink);

            try
            {
                Directory.Delete(target, true);

                var review = new LinkedReview(sandbox);
                var files = new List<FileToReview> { new FileToReview("jdead/G.cs", Path.Combine(link, "G.cs")) };

                var result = review.Files(Path.Combine(repository.Folder, "commitfence.json"), files);
                var coverage = CoverageOf(result, "jdead/G.cs");

                Assert.Empty(result.Findings);
                Assert.Equal(CoverageStatus.Failed, coverage.Status);
                Assert.Equal("not judged: it lies behind the link jdead, and where that link leads cannot be read", coverage.Reason);
                Assert.Equal(ExitCode.Incomplete, result.ExitCode);
                Assert.Empty(review.ReadsOf("G.cs"));
            }
            finally
            {
                TestLink.Remove(link);
            }
        }
    }

    private static bool HasCoverage(ReviewResult result, string what)
    {
        foreach(var entry in result.Coverage)
        {
            if(string.Equals(entry.What, what, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static Coverage CoverageOf(ReviewResult result, string what)
    {
        foreach(var entry in result.Coverage)
        {
            if(string.Equals(entry.What, what, StringComparison.Ordinal))
                return entry;
        }

        Assert.Fail("no coverage for " + what);

        return null;
    }

    /// <summary>
    /// The review as the command line puts it together, over real git and the real analysis of C#, with a file system that
    /// keeps every path the review opens.
    /// </summary>
    private sealed class LinkedReview
    {
        private readonly Lock _gate = new Lock();
        private readonly List<string> _reads = new List<string>();
        private readonly ReviewService _service;

        public LinkedReview(GitSandbox sandbox)
        {
            var fileSystem = new ObservedFileSystem(BeforeRead, AfterRead);
            var git = new GitCommandLine(sandbox.Runner);
            var languages = new List<ILanguage> { new CSharpLanguage(new NoProcessRunner(), fileSystem) };
            var analyses = new ICodeAnalysis[] { new CSharpCodeAnalysis() };
            var settings = new SettingsInTree(fileSystem, new SettingsFile(fileSystem, new SettingsReader(languages)), FixedProduct.ProgramVersion);
            var fileReviewer = new FileReviewer(fileSystem, languages, analyses);
            var clock = new FixedClock(new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero));
            var parts = new ChangeSetReviewParts
            {
                Languages = languages,
                Settings = settings,
                FileReviewer = fileReviewer,
                Git = git,
                FileSystem = fileSystem
            };
            var tree = new TreeReview(new TreeReviewParts
            {
                Clock = clock,
                Git = git,
                ProgramLock = new NoProgramLock(),
                ChangeResolver = new ChangeResolver(git, languages, fileSystem),
                ChangeSetReview = new ChangeSetReview(parts),
                UnstagedReview = new UnstagedFileReview(new UnstagedGitChanges(sandbox.Runner), parts)
            });

            _service = new ReviewService(new NamedFilesReview(clock, settings, fileReviewer, fileSystem), tree, new PushScopeFinder(git), new StagedScopeFinder(git, git));
        }

        public ReviewResult Run(string folder, ReviewScope scope)
        {
            return _service.ReviewChanges(folder, scope, null);
        }

        public ReviewResult Files(string settingsPath, IReadOnlyList<FileToReview> files)
        {
            return _service.ReviewFiles(settingsPath, files);
        }

        /// <summary>
        /// Every path the review opened whose file has the name.
        /// </summary>
        public List<string> ReadsOf(string fileName)
        {
            var reads = new List<string>();

            lock(_gate)
            {
                foreach(var path in _reads)
                {
                    if(string.Equals(Path.GetFileName(path), fileName, StringComparison.OrdinalIgnoreCase))
                        reads.Add(path);
                }
            }

            return reads;
        }

        private void BeforeRead(string path)
        {
            lock(_gate)
            {
                _reads.Add(path);
            }
        }

        private static void AfterRead(string path, string text)
        {
            // the path was kept before it was read
        }
    }
}