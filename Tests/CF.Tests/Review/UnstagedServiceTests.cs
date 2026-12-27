using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CF.Adapters.Git;
using CF.Adapters.Machine;
using CF.Composition;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CF.Languages.CSharp;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The review of unstaged changes as the programs reach it: the review service the composition root builds, with the real
/// git discovery, on real repositories. The review finds the repository from any folder in it, holds the program's lock,
/// never resolves a tree, writes no history, and leaves the index, the refs and the objects as they were; its results, the
/// incomplete ones included, name their scope and the repository it found.
/// </summary>
public sealed class UnstagedServiceTests
{
    private static string SettingsName { get; } = "commitfence.json";

    private static string OrderPath { get; } = "src/Order.cs";

    private static string SiblingPath { get; } = "src/Sibling.cs";

    private static string NewPath { get; } = "src/New.cs";

    private static string MethodA { get; } = "public int A(int x)\n{\n    return x;\n}\n";

    private static string MethodB { get; } = "public int B(int x)\n{\n    return x + 1;\n}\n";

    private static string MethodC { get; } = "public int C(int x)\n{\n    return x + 2;\n}\n";

    private static string OrderCommitted { get; } = ReviewSources.Class("Order", MethodA);

    private static string OrderStaged { get; } = ReviewSources.Class("Order", MethodA, MethodB);

    private static string OrderWorking { get; } = ReviewSources.Class("Order", MethodA, MethodB, MethodC);

    private static string Sibling { get; } = ReviewSources.Class("Sibling", MethodA);

    /// <summary>
    /// Nothing changed since the last commit: the review is clean and empty, names its scope, git's root and no tree, says
    /// that there was nothing to review, took time, and kept no history.
    /// </summary>
    [Fact]
    public void AnUnchangedWorkingFolderGivesAnEmptyCleanResultThatNamesItsScopeAndRepository()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = CommittedRepository(sandbox, "empty");
            var history = new MemoryHistory();

            var result = Compose(sandbox, history).ReviewChanges(repository.Folder, ReviewScope.ForUnstaged(), null);

            Assert.Equal(ReviewOutcome.Clean, result.Outcome);
            Assert.Equal(ExitCode.Passed, result.ExitCode);
            Assert.Equal(ScopeKind.Unstaged, result.Scope);
            Assert.True(result.ReviewedWorkingCopy);
            Assert.Empty(result.Findings);
            Assert.Empty(result.Coverage);
            Assert.Contains(ReviewRun.NothingUnstagedNote, result.Summary, StringComparison.Ordinal);
            Assert.Equal(RootOf(repository), FullPath(result.Repository.WorkFolder));
            AssertNamesNoGitObject(result);
            Assert.True(result.Duration > TimeSpan.Zero, "the review took no time: " + result.Duration);
            Assert.False(result.IsQuick);
            Assert.Equal(0, history.Appends);
        }
    }

    /// <summary>
    /// Method A breaks the method rule and is committed, B was staged, and only C was edited afterwards; an unchanged sibling
    /// breaks the rule too. Started from a folder below the top, the unstaged review reports C alone at git's root, and the
    /// staged review reports B alone. The unstaged review leaves the index, the refs, the objects and the files as they were
    /// and keeps no history.
    /// </summary>
    [Fact]
    public void APartlyStagedFileReportsOnlyTheUnstagedMethodFromAFolderBelowTheRoot()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = CommittedRepository(sandbox, "partly-staged");
            var history = new MemoryHistory();
            var service = Compose(sandbox, history);

            repository.Write(OrderPath, OrderStaged);
            repository.Git("add", OrderPath);
            repository.Write(OrderPath, OrderWorking);
            var stateBefore = repository.CaptureDeveloperState();
            var objectsBefore = ObjectInventory(repository);

            var result = service.ReviewChanges(Path.Combine(repository.Folder, "src"), ReviewScope.ForUnstaged(), null);

            var stateAfter = repository.CaptureDeveloperState();
            var objectsAfter = ObjectInventory(repository);

            var finding = Assert.Single(result.Findings);

            Assert.Equal("DOC1", finding.RuleId);
            Assert.Equal(OrderPath, finding.File);
            Assert.Equal(ReviewSources.LineOf(OrderWorking, "public int C"), finding.Line);
            Assert.Equal(OrderWorking, result.SourceOf(finding));
            Assert.Equal(ExitCode.Blocked, result.ExitCode);
            Assert.Equal(ScopeKind.Unstaged, result.Scope);
            Assert.Equal(new string[] { OrderPath }, ReviewedFiles(result));
            Assert.False(result.IsAddedFile(OrderPath));
            Assert.Equal(RootOf(repository), FullPath(result.Repository.WorkFolder));
            AssertNamesNoGitObject(result);
            Assert.Equal(stateBefore, stateAfter);
            Assert.Equal(objectsBefore, objectsAfter);
            Assert.Equal(0, history.Appends);

            var staged = service.ReviewChanges(repository.Folder, ReviewScope.ForStaged(), null);

            var stagedFinding = Assert.Single(staged.Findings);

            Assert.Equal(OrderPath, stagedFinding.File);
            Assert.Equal(ReviewSources.LineOf(OrderStaged, "public int B"), stagedFinding.Line);
        }
    }

    /// <summary>
    /// A file git neither tracks nor ignores is judged whole and recorded as added; an ignored file is not reviewed.
    /// </summary>
    [Fact]
    public void ANewFileIsJudgedWholeAndRecordedAsAdded()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = CommittedRepository(sandbox, "untracked");
            var source = ReviewSources.Class("Fresh", MethodB);

            repository.Write(NewPath, source);
            repository.Write("bin/Ignored.cs", ReviewSources.Class("Ignored", MethodC));

            var result = Compose(sandbox, new MemoryHistory()).ReviewChanges(repository.Folder, ReviewScope.ForUnstaged(), null);

            var finding = Assert.Single(result.Findings);

            Assert.Equal(NewPath, finding.File);
            Assert.Equal(ReviewSources.LineOf(source, "public int B"), finding.Line);
            Assert.Equal(new string[] { NewPath }, ReviewedFiles(result));
            Assert.True(result.IsAddedFile(NewPath));
            Assert.Equal(ExitCode.Blocked, result.ExitCode);
        }
    }

    /// <summary>
    /// A settings file named outside the repository replaces the repository's own: the repository forbids only a method
    /// named Run, which the change does not add, and the named file asks for documentation, which the change lacks.
    /// </summary>
    [Fact]
    public void ASettingsFileOutsideTheRepositoryIsTheOneUsed()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("external-settings");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.NoRun), new FileText(OrderPath, OrderCommitted));
            repository.Commit("initial");
            repository.Write(OrderPath, OrderStaged);

            var external = Path.Combine(sandbox.Root, "outside", "team.json");

            Directory.CreateDirectory(Path.GetDirectoryName(external));
            File.WriteAllText(external, ReviewSources.Settings(ReviewSources.Documented));
            var service = Compose(sandbox, new MemoryHistory());

            var own = service.ReviewChanges(repository.Folder, ReviewScope.ForUnstaged(), null);
            var named = service.ReviewChanges(repository.Folder, ReviewScope.ForUnstaged(), external);

            Assert.Empty(own.Findings);
            Assert.Equal(ExitCode.Passed, own.ExitCode);

            var finding = Assert.Single(named.Findings);

            Assert.Equal("DOC1", finding.RuleId);
            Assert.Equal(ReviewSources.LineOf(OrderStaged, "public int B"), finding.Line);
            Assert.Equal(ScopeKind.Unstaged, named.Scope);
        }
    }

    /// <summary>
    /// Modified, untracked and intent-to-add files of a folder left out are only counted, one of them behind a filter whose
    /// lines git cannot give; the same filter on a source beside the folder still ends the review incomplete.
    /// </summary>
    [Fact]
    public void AFolderLeftOutIsOnlyCountedAndItsFilterStopsNothing()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = ExcludingRepository(sandbox, "excluded");
            var service = Compose(sandbox, new MemoryHistory());

            repository.Write("src/Gen/Tracked.cs", ReviewSources.Class("Tracked", MethodA, MethodB));
            repository.Write("src/Gen/Untracked.cs", ReviewSources.Class("Untracked", MethodB));
            repository.Write("src/Gen/Intended.cs", ReviewSources.Class("Intended", MethodB));
            repository.Git("add", "--intent-to-add", "src/Gen/Intended.cs");

            var excludedOnly = service.ReviewChanges(repository.Folder, ReviewScope.ForUnstaged(), null);

            repository.Write(OrderPath, OrderStaged);

            var mixed = service.ReviewChanges(repository.Folder, ReviewScope.ForUnstaged(), null);

            repository.Write("src/Filtered.cs", ReviewSources.Class("Filtered", MethodA, MethodB));

            var filtered = service.ReviewChanges(repository.Folder, ReviewScope.ForUnstaged(), null);

            Assert.Equal(ExitCode.Passed, excludedOnly.ExitCode);
            Assert.Empty(excludedOnly.Coverage);
            Assert.Contains("3 files excluded by folder settings.", excludedOnly.Summary, StringComparison.Ordinal);
            Assert.Equal(OrderPath, Assert.Single(mixed.Findings).File);
            Assert.Equal(ExitCode.Blocked, mixed.ExitCode);
            Assert.Equal(OrderPath, Assert.Single(mixed.Coverage).What);
            Assert.False(mixed.IsAddedFile("src/Gen/Untracked.cs"));
            Assert.Equal(ExitCode.Incomplete, filtered.ExitCode);
            Assert.Contains("src/Filtered.cs through the filter same", DescribeCoverage(filtered), StringComparison.Ordinal);
            Assert.DoesNotContain("src/Gen/", DescribeCoverage(filtered), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A generator removes a new file of a folder left out right after git listed it, in both discoveries: the review of the
    /// source beside the folder is complete, and each discovery's file is out of it.
    /// </summary>
    [Fact]
    public void AFileOfAFolderLeftOutThatVanishesAfterItIsListedStopsNothing()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = ExcludingRepository(sandbox, "excluded-vanishing");
            var generated = Path.Combine(repository.Folder, "src", "Gen", "Passing.cs");
            var runner = new RegeneratingRunner(sandbox.Runner, generated, Sibling);
            var changes = new UnstagedGitChanges(runner);

            repository.Write(NewPath, ReviewSources.Class("New", MethodB));

            var result = DirectTree(sandbox, new RecordingLock(), changes).Review(repository.Folder, ReviewScope.ForUnstaged(), null);

            Assert.Equal(2, runner.Removals);
            Assert.Equal(NewPath, Assert.Single(result.Findings).File);
            Assert.Equal(NewPath, Assert.Single(result.Coverage).What);
            Assert.Equal(ExitCode.Blocked, result.ExitCode);
            Assert.Contains("1 file excluded by folder settings.", result.Summary, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A new linked folder and a nested repository in a folder left out get no note and no coverage, while the breach beside
    /// the folder blocks; the file behind the link is counted, the nested repository is no file. The same two outside the
    /// folder keep their notes.
    /// </summary>
    [Fact]
    public void ALinkAndANestedRepositoryOfAFolderLeftOutAreNotNoted()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = ExcludingRepository(sandbox, "excluded-links");
            var service = Compose(sandbox, new MemoryHistory());

            repository.Write(NewPath, ReviewSources.Class("New", MethodB));
            AddLinkAndNestedRepository(sandbox, repository, "src/Gen");

            var excluded = service.ReviewChanges(repository.Folder, ReviewScope.ForUnstaged(), null);

            AddLinkAndNestedRepository(sandbox, repository, "vendor");

            var beside = service.ReviewChanges(repository.Folder, ReviewScope.ForUnstaged(), null);

            Assert.Equal(NewPath, Assert.Single(excluded.Findings).File);
            Assert.Equal(NewPath, Assert.Single(excluded.Coverage).What);
            Assert.Equal(ExitCode.Blocked, excluded.ExitCode);
            Assert.DoesNotContain("src/Gen", excluded.Summary, StringComparison.Ordinal);
            Assert.Contains("1 file excluded by folder settings.", excluded.Summary, StringComparison.Ordinal);
            Assert.Contains("The nested repository vendor/inner was not reviewed", beside.Summary, StringComparison.Ordinal);
            Assert.Contains("The new link vendor/linked was not followed.", beside.Summary, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// An index with an unresolved conflict ends the review incomplete before anything is judged, the valid unstaged change
    /// beside it included; the result keeps its scope and the repository.
    /// </summary>
    [Fact]
    public void AConflictEndsTheReviewIncompleteBeforeAnyFileIsJudged()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = CommittedRepository(sandbox, "conflict");

            repository.Git("checkout", "-q", "-b", "other");
            repository.Write(OrderPath, ReviewSources.Class("Order", MethodB));
            repository.Commit("other side");
            repository.Git("checkout", "-q", "main");
            repository.Write(OrderPath, ReviewSources.Class("Order", MethodC));
            repository.Commit("this side");

            var merge = sandbox.RunGit(repository.Folder, "merge", "-q", "other");

            Assert.NotEqual(0, merge.ExitCode);
            repository.Write(SiblingPath, ReviewSources.Class("Sibling", MethodA, MethodC));
            var history = new MemoryHistory();

            var result = Compose(sandbox, history).ReviewChanges(repository.Folder, ReviewScope.ForUnstaged(), null);

            Assert.Equal(ReviewOutcome.Incomplete, result.Outcome);
            Assert.Equal(ExitCode.Incomplete, result.ExitCode);
            Assert.Empty(result.Findings);
            Assert.Empty(ReviewedFiles(result));
            Assert.Contains(result.Coverage, IsFailedScope);
            Assert.Contains(OrderPath, DescribeCoverage(result), StringComparison.Ordinal);
            Assert.Equal(ScopeKind.Unstaged, result.Scope);
            Assert.Equal(RootOf(repository), FullPath(result.Repository.WorkFolder));
            AssertNamesNoGitObject(result);
            Assert.Equal(0, history.Appends);
        }
    }

    /// <summary>
    /// A folder in no repository, and a repository whose index git cannot read, end the review incomplete; each result
    /// names its scope, and the second the repository found.
    /// </summary>
    [Fact]
    public void AFolderOutsideARepositoryAndABrokenIndexAreIncompleteAndKeepTheScope()
    {
        using(var sandbox = new GitSandbox())
        {
            var service = Compose(sandbox, new MemoryHistory());
            var plain = Path.Combine(sandbox.Root, "plain");

            Directory.CreateDirectory(plain);

            var outside = service.ReviewChanges(plain, ReviewScope.ForUnstaged(), null);

            Assert.Equal(ReviewOutcome.Incomplete, outside.Outcome);
            Assert.Equal(ScopeKind.Unstaged, outside.Scope);
            Assert.Null(outside.Repository);
            Assert.Contains("not inside a git repository", DescribeCoverage(outside), StringComparison.Ordinal);

            var repository = CommittedRepository(sandbox, "broken-index");

            File.WriteAllText(Path.Combine(repository.Folder, ".git", "index"), "not an index");

            var broken = service.ReviewChanges(repository.Folder, ReviewScope.ForUnstaged(), null);

            Assert.Equal(ReviewOutcome.Incomplete, broken.Outcome);
            Assert.Empty(broken.Findings);
            Assert.Contains(broken.Coverage, IsFailedScope);
            Assert.Equal(ScopeKind.Unstaged, broken.Scope);
            Assert.Equal(RootOf(repository), FullPath(broken.Repository.WorkFolder));
        }
    }

    /// <summary>
    /// A settings file the change made wrong stops the review with the settings error, which the command line answers
    /// with its exit code for bad settings.
    /// </summary>
    [Fact]
    public void AWrongSettingsFileStopsTheReviewWithTheSettingsError()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = CommittedRepository(sandbox, "bad-settings");

            repository.Write(SettingsName, "{ \"rules\": [ \n");

            var thrown = (SettingsException)null;

            try
            {
                Compose(sandbox, new MemoryHistory()).ReviewChanges(repository.Folder, ReviewScope.ForUnstaged(), null);
            }
            catch(SettingsException exception)
            {
                thrown = exception;
            }

            Assert.NotNull(thrown);
        }
    }

    /// <summary>
    /// The review of unstaged changes runs while the program's lock is held, reads git's discovery twice, and never reaches
    /// the resolver of trees: a resolver asked about the unstaged changes would end the review incomplete.
    /// </summary>
    [Fact]
    public void TheUnstagedReviewRunsUnderTheLockAndNeverResolvesATree()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = CommittedRepository(sandbox, "locked");
            var programLock = new RecordingLock();
            var changes = new LockCheckingChanges(new UnstagedGitChanges(sandbox.Runner), programLock);

            repository.Write(OrderPath, OrderStaged);

            var result = DirectTree(sandbox, programLock, changes).Review(repository.Folder, ReviewScope.ForUnstaged(), null);

            Assert.Equal(ExitCode.Blocked, result.ExitCode);
            Assert.Single(result.Findings);
            Assert.Equal(new bool[] { true, true }, changes.HeldAtRead);
            Assert.Equal(1, programLock.Holds);
            Assert.False(programLock.Held);
        }
    }

    /// <summary>
    /// A lock an update holds too long ends the review incomplete with the reason, its scope and the repository found.
    /// </summary>
    [Fact]
    public void ALockThatCannotBeTakenKeepsTheScopeAndTheRepository()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = CommittedRepository(sandbox, "lock-timeout");
            var changes = new LockCheckingChanges(new UnstagedGitChanges(sandbox.Runner), new RecordingLock());

            repository.Write(OrderPath, OrderStaged);

            var result = DirectTree(sandbox, new TimedOutLock(), changes).Review(repository.Folder, ReviewScope.ForUnstaged(), null);

            Assert.Equal(ReviewOutcome.Incomplete, result.Outcome);
            Assert.Contains(TimedOutLock.Reason, DescribeCoverage(result), StringComparison.Ordinal);
            Assert.Equal(ScopeKind.Unstaged, result.Scope);
            Assert.Equal(RootOf(repository), FullPath(result.Repository.WorkFolder));
            Assert.Empty(changes.HeldAtRead);
        }
    }

    /// <summary>
    /// A misrouted unstaged scope that reaches the resolver of trees is refused: the unstaged changes are in no tree.
    /// </summary>
    [Fact]
    public void TheResolverOfTreesRefusesTheUnstagedScopeBecauseNoTreeHoldsIt()
    {
        using(var harness = new ReviewHarness())
        {
            var resolver = new ChangeResolver(harness.Git, harness.Languages, harness.FileSystem);
            var refused = (ScopeException)null;

            try
            {
                resolver.Resolve(harness.Fake.Repository, ReviewScope.ForUnstaged());
            }
            catch(ScopeException exception)
            {
                refused = exception;
            }

            Assert.NotNull(refused);
            Assert.Contains("no tree", refused.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The command line, as the composition root builds it: a breach in an unstaged method blocks from a folder below the
    /// top, an unchanged working folder passes, a wrong settings file is bad settings, and no history is kept.
    /// </summary>
    [Fact]
    public void TheCommandLineReviewsUnstagedChangesThroughTheComposedService()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = CommittedRepository(sandbox, "command");

            var clean = sandbox.RunProgram(repository.Folder, "review", "--unstaged");

            Assert.True(clean.ExitCode == 0, Describe("an unchanged working folder", clean));

            repository.Write(OrderPath, OrderStaged);

            var blocked = sandbox.RunProgram(Path.Combine(repository.Folder, "src"), "review", "--unstaged");

            Assert.True(blocked.ExitCode == 1, Describe("an unstaged breach", blocked));
            Assert.Contains($"{OrderPath}({ReviewSources.LineOf(OrderStaged, "public int B")},", blocked.Output, StringComparison.Ordinal);

            repository.Write(SettingsName, "{ \"rules\": [ \n");

            var wrong = sandbox.RunProgram(repository.Folder, "review", "--unstaged");

            Assert.True(wrong.ExitCode == 3, Describe("a wrong settings file", wrong));
            Assert.Empty(HistoryFiles(sandbox.DataFolder));
        }
    }

    private static SandboxRepository CommittedRepository(GitSandbox sandbox, string name)
    {
        var repository = sandbox.CreateRepository(name);

        repository.WriteProject(ReviewSources.Settings(ReviewSources.Documented), new FileText(OrderPath, OrderCommitted), new FileText(SiblingPath, Sibling));
        repository.Commit("initial");

        return repository;
    }

    /// <summary>
    /// A repository whose settings leave out <c>src/Gen</c>, with a source there and one beside it that git runs through a
    /// filter before it compares them.
    /// </summary>
    private static SandboxRepository ExcludingRepository(GitSandbox sandbox, string name)
    {
        var repository = sandbox.CreateRepository(name);
        var settings = "{ \"excludeFolders\": [\"src/Gen\"], \"rules\": [" + ReviewSources.Documented + "] }\n";

        repository.WriteProject(settings, new FileText(OrderPath, OrderCommitted), new FileText("src/Gen/Tracked.cs", ReviewSources.Class("Tracked", MethodA)), new FileText("src/Filtered.cs", ReviewSources.Class("Filtered", MethodA)));
        repository.Write(".gitattributes", "src/Gen/*.cs filter=same\nsrc/Filtered.cs filter=same\n");
        repository.Git("config", "filter.same.clean", "cat");
        repository.Commit("initial");

        return repository;
    }

    /// <summary>
    /// Puts a link to a folder outside the repository, with one source in it, and a repository of its own in the folder.
    /// </summary>
    private static void AddLinkAndNestedRepository(GitSandbox sandbox, SandboxRepository repository, string folder)
    {
        var outside = Path.Combine(sandbox.Root, "outside");
        var parent = Path.Combine(repository.Folder, folder.Replace('/', Path.DirectorySeparatorChar));
        var nested = Path.Combine(parent, "inner");

        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(outside, "Outside.cs"), Sibling);
        Directory.CreateDirectory(nested);
        sandbox.Git(nested, "init");
        File.WriteAllText(Path.Combine(nested, "Inner.cs"), Sibling);

        Assert.True(TestLink.TryFolderLink(Path.Combine(parent, "linked"), outside), "the link to a folder was not made");
    }

    /// <summary>
    /// The review service as the composition root builds it, with git and the language run in the sandbox's environment, the
    /// history in memory and the real discovery of unstaged changes.
    /// </summary>
    private static ReviewService Compose(GitSandbox sandbox, MemoryHistory history)
    {
        var runner = sandbox.Runner;
        var fileSystem = new SystemFileSystem();
        var git = new GitCommandLine(runner);
        var languages = Languages(sandbox);

        return CompositionRoot.CreateReviewService(new ReviewServiceRequest
        {
            Parts = new CompositionParts
            {
                FileSystem = fileSystem,
                Clock = new SystemClock(),
                ProcessRunner = runner,
                DataFolder = new FixedDataFolder(sandbox.DataFolder),
                Git = git,
                ProductInfo = new ProductInfoService()
            },
            Languages = languages,
            Analyses = new ICodeAnalysis[] { new CSharpCodeAnalysis() },
            SettingsFile = new SettingsFile(fileSystem, new SettingsReader(languages)),
            History = history,
            Status = git,
            UnstagedChanges = new UnstagedGitChanges(runner)
        });
    }

    /// <summary>
    /// The review of a repository with the lock and the discovery given, and a resolver of trees whose git is the real one.
    /// </summary>
    private static TreeReview DirectTree(GitSandbox sandbox, IProgramLock programLock, IUnstagedChanges changes)
    {
        var fileSystem = new SystemFileSystem();
        var git = new GitCommandLine(sandbox.Runner);
        var languages = Languages(sandbox);
        var analyses = new ICodeAnalysis[] { new CSharpCodeAnalysis() };
        var settingsFile = new SettingsFile(fileSystem, new SettingsReader(languages));
        var parts = new ChangeSetReviewParts
        {
            Languages = languages,
            Settings = new SettingsInTree(fileSystem, settingsFile, new ProductInfoService().Version),
            FileReviewer = new FileReviewer(fileSystem, languages, analyses),
            Git = git,
            FileSystem = fileSystem
        };

        return new TreeReview(new TreeReviewParts
        {
            Clock = new SystemClock(),
            Git = git,
            ProgramLock = programLock,
            ChangeResolver = new ChangeResolver(git, languages, fileSystem),
            ChangeSetReview = new ChangeSetReview(parts),
            UnstagedReview = new UnstagedFileReview(changes, parts)
        });
    }

    private static List<ILanguage> Languages(GitSandbox sandbox)
    {
        return new List<ILanguage> { new CSharpLanguage(sandbox.Runner, new SystemFileSystem()) };
    }

    private static string RootOf(SandboxRepository repository)
    {
        return FullPath(repository.Git("rev-parse", "--show-toplevel"));
    }

    private static string FullPath(string path)
    {
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    private static void AssertNamesNoGitObject(ReviewResult result)
    {
        Assert.Equal(string.Empty, result.TreeReviewed);
        Assert.Equal(string.Empty, result.BaseTreeReviewed);
        Assert.Equal(string.Empty, result.CommitReviewed);
        Assert.Equal(string.Empty, result.RemoteAddress);
    }

    private static List<string> ReviewedFiles(ReviewResult result)
    {
        var paths = new List<string>();

        foreach(var entry in result.Coverage)
        {
            if(entry.Kind == CoverageKind.File && entry.Status == CoverageStatus.Reviewed)
                paths.Add(entry.What);
        }

        return paths;
    }

    private static bool IsFailedScope(Coverage entry)
    {
        return string.CompareOrdinal(entry.What, "review scope") == 0 && entry.Status == CoverageStatus.Failed;
    }

    private static string DescribeCoverage(ReviewResult result)
    {
        var text = new StringBuilder();

        foreach(var entry in result.Coverage)
        {
            text.Append(entry.What).Append(": ").Append(entry.Status).Append(", ").Append(entry.Reason).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>
    /// Every file under the repository's objects folder, one to a line, in a fixed order: a tree or blob git wrote shows as a
    /// new file.
    /// </summary>
    private static string ObjectInventory(SandboxRepository repository)
    {
        var objects = Path.Combine(repository.Folder, ".git", "objects");
        var files = new List<string>();

        foreach(var path in Directory.EnumerateFiles(objects, "*", SearchOption.AllDirectories))
        {
            files.Add(Path.GetRelativePath(objects, path).Replace('\\', '/'));
        }

        files.Sort(string.CompareOrdinal);

        return string.Join("\n", files);
    }

    private static List<string> HistoryFiles(string dataFolder)
    {
        var found = new List<string>();

        if(!Directory.Exists(dataFolder))
            return found;

        foreach(var path in Directory.EnumerateFiles(dataFolder, "history*", SearchOption.AllDirectories))
        {
            found.Add(path);
        }

        return found;
    }

    private static string Describe(string what, ProcessResult result)
    {
        return $"{what} ended with {result.ExitCode}:{Environment.NewLine}{result.Output}{result.Error}";
    }

    /// <summary>
    /// A program lock that counts its holds and says whether it is held now.
    /// </summary>
    private sealed class RecordingLock : IProgramLock
    {
        public bool Held { get; private set; }

        public int Holds { get; private set; }

        public IDisposable HoldForReview()
        {
            Held = true;
            Holds++;

            return new Release(this);
        }

        private void Let()
        {
            Held = false;
        }

        private sealed class Release : IDisposable
        {
            private readonly RecordingLock _owner;

            public Release(RecordingLock owner)
            {
                _owner = owner;
            }

            public void Dispose()
            {
                _owner.Let();
            }
        }
    }

    /// <summary>
    /// A program lock an update holds for too long, as the file lock says it.
    /// </summary>
    private sealed class TimedOutLock : IProgramLock
    {
        public static string Reason { get; } = "an update of the program has held the lock for too long";

        public IDisposable HoldForReview()
        {
            throw new TimeoutException(Reason);
        }
    }

    /// <summary>
    /// The real discovery, recording at each reading whether the program's lock was held.
    /// </summary>
    private sealed class LockCheckingChanges : IUnstagedChanges
    {
        private readonly IUnstagedChanges _inner;
        private readonly RecordingLock _programLock;

        public LockCheckingChanges(IUnstagedChanges inner, RecordingLock programLock)
        {
            _inner = inner;
            _programLock = programLock;
        }

        public List<bool> HeldAtRead { get; } = new List<bool>();

        public UnstagedChangeList Read(RepositoryLocation repository, Func<string, string> languageOf, Func<string, bool> skipExcluded = null)
        {
            HeldAtRead.Add(_programLock.Held);

            return _inner.Read(repository, languageOf, skipExcluded);
        }
    }
}