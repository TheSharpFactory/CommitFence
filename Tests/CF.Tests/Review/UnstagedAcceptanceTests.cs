using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CF.Cli.Console;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Texts;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The release gate of "commitfence review --unstaged", run as a user runs it: the program built from these sources, started
/// as its own process on a disposable repository, without git's switch that keeps optional locks off. Method A of a file
/// breaks a method rule and is committed, an unchanged sibling file breaks it too, method B was staged and only method C
/// was edited afterwards, and a new file breaks the rule. The unstaged gate reports C and the new file, the staged gate B,
/// and "git add" moves the work from one gate to the other. Around every unstaged review the test measures the index bytes,
/// the refs, every file of the object store and every working file itself; only an output file the command was asked to
/// write may differ.
/// </summary>
public sealed class UnstagedAcceptanceTests
{
    private static string OrderPath { get; } = "src/Order.cs";

    private static string SiblingPath { get; } = "src/Sibling.cs";

    private static string FreshPath { get; } = "src/Fresh.cs";

    private static string GitFolderName { get; } = ".git";

    private static string BrokenSettings { get; } = "{ \"rules\": [ \n";

    private static string PromptOpening { get; } = "CommitFence, reviewing the unstaged changes in this repository's working folder, found ";

    private static string WorkingCopyExcerpt { get; } = "Working-copy excerpt captured during review";

    private static string MethodA { get; } = "public int A(int x)\n{\n    return x;\n}\n";

    private static string MethodB { get; } = "public int B(int x)\n{\n    return x + 1;\n}\n";

    private static string MethodC { get; } = "public int C(int x)\n{\n    return x + 2;\n}\n";

    private static string MethodD { get; } = "public int D(int x)\n{\n    return x + 3;\n}\n";

    private static string OrderCommitted { get; } = ReviewSources.Class("Order", MethodA);

    private static string OrderStaged { get; } = ReviewSources.Class("Order", MethodA, MethodB);

    private static string OrderWorking { get; } = ReviewSources.Class("Order", MethodA, MethodB, MethodC);

    private static string Sibling { get; } = ReviewSources.Class("Sibling", MethodA);

    private static string Fresh { get; } = ReviewSources.Class("Fresh", MethodD);

    private static string WarnDocumented { get; } = /*lang=json,strict*/ """
        {
            "id": "DOC9",
            "language": "csharp",
            "for": "method",
            "severity": "warn",
            "title": "A method should have documentation",
            "require": { "documentationPresent": true }
        }
        """;

    private static string BlockC
    {
        get { return Place(OrderPath, ReviewSources.LineOf(OrderWorking, "public int C"), "error DOC1"); }
    }

    private static string BlockB
    {
        get { return Place(OrderPath, ReviewSources.LineOf(OrderWorking, "public int B"), "error DOC1"); }
    }

    private static string BlockFresh
    {
        get { return Place(FreshPath, ReviewSources.LineOf(Fresh, "public int D"), "error DOC1"); }
    }

    /// <summary>
    /// Started from the src folder, the unstaged gate reports method C and the new file in the plain text, the agent prompt
    /// and the SARIF log, and nothing of the committed method A, the staged method B or the unchanged sibling: two files are
    /// reviewed, each finding is on its path from the top of the repository, the log is marked unstaged and names no commit,
    /// tree or path of this machine. Each of the three runs leaves the index, the refs, the objects and the files as they were.
    /// </summary>
    [Fact]
    public void ThePartlyStagedFixtureReportsOnlyTheUnstagedWorkInEveryFormatFromASubfolder()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = PartlyStagedRepository(sandbox, "gate");
            var src = Path.Combine(repository.Folder, "src");

            var text = ReviewReadOnly(sandbox, repository, src, "review", "--unstaged");
            var prompt = ReviewReadOnly(sandbox, repository, src, "review", "--unstaged", "--format", "prompt");
            var sarif = ReviewReadOnly(sandbox, repository, src, "review", "--unstaged", "--format", "sarif");

            Assert.True(text.ExitCode == 1, Describe("the plain text", text));
            Assert.Contains(PlainTextReporter.UnstagedScopeLine, text.Output, StringComparison.Ordinal);
            Assert.Equal(new string[] { BlockFresh, BlockC }, FindingPlaces(text.Output));
            Assert.Contains("2 of 2 files reviewed", text.Output, StringComparison.Ordinal);
            Assert.DoesNotContain(SiblingPath, text.Output, StringComparison.Ordinal);

            Assert.True(prompt.ExitCode == 1, Describe("the prompt", prompt));
            Assert.StartsWith(PromptOpening, prompt.Output, StringComparison.Ordinal);
            Assert.Contains(OrderPath, prompt.Output, StringComparison.Ordinal);
            Assert.Contains(FreshPath, prompt.Output, StringComparison.Ordinal);
            Assert.Contains(WorkingCopyExcerpt, prompt.Output, StringComparison.Ordinal);
            Assert.DoesNotContain(SiblingPath, prompt.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("push", prompt.Output, StringComparison.OrdinalIgnoreCase);

            Assert.True(sarif.ExitCode == 1, Describe("the SARIF log", sarif));

            var run = Assert.Single(ReadLog(sarif.Output).Runs);

            Assert.Equal(new string[] { BlockFresh, BlockC }, SarifPlaces(run));
            Assert.Equal("unstaged", run.Properties.Scope);
            Assert.Equal("blocked", run.Properties.Outcome);
            Assert.Equal(1, run.Properties.ExitCode);
            Assert.Equal(2, run.Properties.Coverage.Reviewed);
            Assert.Null(run.Properties.Commit);
            Assert.Null(run.Properties.TreeReviewed);
            Assert.Null(run.Properties.BaseTreeReviewed);
            Assert.Null(run.VersionControlProvenance);
            AssertNoPathOf(repository.Folder, sarif.Output);
        }
    }

    /// <summary>
    /// "git add" moves work between the gates: first the unstaged gate has C and the new file and the staged gate B; after the
    /// new file is added the unstaged gate has C alone and the staged gate B and the new file; after the rest is added the
    /// unstaged gate is clean and says there was nothing to review, while the staged gate has all three. The staged gate may
    /// write git objects, so only the unstaged reviews are measured.
    /// </summary>
    [Fact]
    public void GitAddMovesEachFindingFromTheUnstagedGateToTheStagedGate()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = PartlyStagedRepository(sandbox, "switch");
            var root = repository.Folder;

            var unstaged = ReviewReadOnly(sandbox, repository, root, "review", "--unstaged");
            var staged = Review(sandbox, root, "review", "--staged");

            Assert.True(unstaged.ExitCode == 1, Describe("the first unstaged review", unstaged));
            Assert.Equal(new string[] { BlockFresh, BlockC }, FindingPlaces(unstaged.Output));
            Assert.True(staged.ExitCode == 1, Describe("the first staged review", staged));
            Assert.Equal(new string[] { BlockB }, FindingPlaces(staged.Output));

            repository.Git("add", FreshPath);

            var unstagedAfterNew = ReviewReadOnly(sandbox, repository, root, "review", "--unstaged");
            var stagedAfterNew = Review(sandbox, root, "review", "--staged");

            Assert.True(unstagedAfterNew.ExitCode == 1, Describe("the unstaged review after the new file was added", unstagedAfterNew));
            Assert.Equal(new string[] { BlockC }, FindingPlaces(unstagedAfterNew.Output));
            Assert.True(stagedAfterNew.ExitCode == 1, Describe("the staged review after the new file was added", stagedAfterNew));
            Assert.Equal(new string[] { BlockFresh, BlockB }, FindingPlaces(stagedAfterNew.Output));

            repository.Git("add", OrderPath);

            var unstagedEmpty = ReviewReadOnly(sandbox, repository, root, "review", "--unstaged");
            var stagedAll = Review(sandbox, root, "review", "--staged");

            Assert.True(unstagedEmpty.ExitCode == 0, Describe("the unstaged review after everything was added", unstagedEmpty));
            Assert.Empty(FindingPlaces(unstagedEmpty.Output));
            Assert.Contains(ReviewRun.NothingUnstagedNote, unstagedEmpty.Output, StringComparison.Ordinal);
            Assert.True(stagedAll.ExitCode == 1, Describe("the staged review after everything was added", stagedAll));
            Assert.Equal(new string[] { BlockFresh, BlockB, BlockC }, FindingPlaces(stagedAll.Output));
        }
    }

    /// <summary>
    /// A settings file outside the repository replaces the repository's own: its rule only warns, so the review passes with
    /// exit code 0 and the SARIF log it writes outside the repository says so, while the console keeps the plain text. A
    /// prompt written to a file inside the repository is the one file the run changed. A broken settings file named on the
    /// command line is bad settings, exit code 3.
    /// </summary>
    [Fact]
    public void AnOutsideSettingsFileAndOutputFilesAreTheOnlyExtraInputsAndWrites()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = CommittedRepository(sandbox, "outputs");
            var src = Path.Combine(repository.Folder, "src");
            var outside = Path.Combine(sandbox.Root, "outside");
            var warnSettings = Path.Combine(outside, "warn.json");
            var brokenSettings = Path.Combine(outside, "broken.json");
            var outsideReport = Path.Combine(outside, "reports", "unstaged.sarif");

            Directory.CreateDirectory(outside);
            File.WriteAllText(warnSettings, ReviewSources.Settings(WarnDocumented));
            File.WriteAllText(brokenSettings, BrokenSettings);
            repository.Write(OrderPath, OrderStaged);

            var warned = ReviewReadOnly(sandbox, repository, src, "review", "--unstaged", "--settings", warnSettings, "--format", "sarif", "--output", outsideReport);

            Assert.True(warned.ExitCode == 0, Describe("the review with the outside settings", warned));
            Assert.Contains(PlainTextReporter.UnstagedScopeLine, warned.Output, StringComparison.Ordinal);
            Assert.Equal(new string[] { Place(OrderPath, ReviewSources.LineOf(OrderStaged, "public int B"), "warning DOC9") }, FindingPlaces(warned.Output));

            var run = Assert.Single(ReadLog(File.ReadAllText(outsideReport)).Runs);
            var result = Assert.Single(run.Results);

            Assert.Equal("warning", result.Level);
            Assert.Equal("DOC9", result.RuleId);
            Assert.Equal(OrderPath, Assert.Single(result.Locations).PhysicalLocation.ArtifactLocation.Uri);
            Assert.Equal("unstaged", run.Properties.Scope);
            Assert.Equal("warned", run.Properties.Outcome);
            Assert.Equal(0, run.Properties.ExitCode);

            var promptFile = "src/reports/prompt.txt";
            var skipped = new string[] { GitFolderName, promptFile };
            var before = RepositoryState(repository, skipped);

            var blocked = Review(sandbox, src, "review", "--unstaged", "--format", "prompt", "--output", "reports/prompt.txt");

            var after = RepositoryState(repository, skipped);

            Assert.Equal(before, after);
            Assert.True(blocked.ExitCode == 1, Describe("the review that writes its prompt into the repository", blocked));
            Assert.Equal(new string[] { Place(OrderPath, ReviewSources.LineOf(OrderStaged, "public int B"), "error DOC1") }, FindingPlaces(blocked.Output));

            var written = File.ReadAllText(Path.Combine(repository.Folder, promptFile));

            Assert.StartsWith(PromptOpening, written, StringComparison.Ordinal);
            Assert.Contains(OrderPath, written, StringComparison.Ordinal);
            File.Delete(Path.Combine(repository.Folder, promptFile));
            Directory.Delete(Path.Combine(src, "reports"));

            var broken = ReviewReadOnly(sandbox, repository, src, "review", "--unstaged", "--settings", brokenSettings);

            Assert.True(broken.ExitCode == 3, Describe("the review with broken outside settings", broken));
        }
    }

    /// <summary>
    /// A tracked file whose bytes are unchanged but whose time is newer passes clean, with nothing to review, and git still
    /// sees the file's cached state as stale afterwards: the review did not refresh the index. An index with an unresolved
    /// conflict, sorted after a valid changed file that breaks the rule, ends the review incomplete with exit code 2 before
    /// either file is judged, in the plain text and in the SARIF log.
    /// </summary>
    [Fact]
    public void ATimestampOnlyChangePassesCleanAndAConflictEndsIncomplete()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = CommittedRepository(sandbox, "timestamp");
            var sibling = Path.Combine(repository.Folder, SiblingPath);

            File.WriteAllText(sibling, Sibling);
            File.SetLastWriteTimeUtc(sibling, File.GetLastWriteTimeUtc(sibling).AddHours(1));
            Assert.Contains(SiblingPath, repository.Git("diff-files", "--name-only"), StringComparison.Ordinal);

            var clean = ReviewReadOnly(sandbox, repository, repository.Folder, "review", "--unstaged", "--format", "sarif");

            Assert.True(clean.ExitCode == 0, Describe("the timestamp-only review", clean));
            Assert.Contains(SiblingPath, repository.Git("diff-files", "--name-only"), StringComparison.Ordinal);

            var cleanRun = Assert.Single(ReadLog(clean.Output).Runs);

            Assert.Equal("clean", cleanRun.Properties.Outcome);
            Assert.Equal(ReviewRun.NothingUnstagedNote, cleanRun.Properties.Summary);
            Assert.Equal(0, cleanRun.Properties.Coverage.Reviewed);
            Assert.Empty(cleanRun.Results);

            MakeConflictOnSibling(sandbox, repository);
            repository.Write(OrderPath, OrderStaged);

            var text = ReviewReadOnly(sandbox, repository, repository.Folder, "review", "--unstaged");
            var sarif = ReviewReadOnly(sandbox, repository, repository.Folder, "review", "--unstaged", "--format", "sarif");

            Assert.True(text.ExitCode == 2, Describe("the plain text with a conflict", text));
            Assert.Empty(FindingPlaces(text.Output));
            Assert.True(sarif.ExitCode == 2, Describe("the SARIF log with a conflict", sarif));

            var run = Assert.Single(ReadLog(sarif.Output).Runs);

            Assert.Equal("incomplete", run.Properties.Outcome);
            Assert.Equal(2, run.Properties.ExitCode);
            Assert.Equal(0, run.Properties.Coverage.Reviewed);
            Assert.Empty(run.Results);
            Assert.Contains(SiblingPath, DescribeCoverage(run), StringComparison.Ordinal);
            Assert.Contains("failed", DescribeCoverage(run), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Before the first commit a new file is reviewed once; after "git add -N" it is still reviewed once, as an addition; after
    /// "git add" it leaves the unstaged gate, which passes, and the staged gate reports it.
    /// </summary>
    [Fact]
    public void ANewFileBeforeTheFirstCommitIsReviewedOnceUntilItIsAdded()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("unborn");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Documented), new FileText(FreshPath, Fresh));

            var untracked = ReviewReadOnly(sandbox, repository, repository.Folder, "review", "--unstaged");

            Assert.True(untracked.ExitCode == 1, Describe("the review before the first commit", untracked));
            Assert.Equal(new string[] { BlockFresh }, FindingPlaces(untracked.Output));

            repository.Git("add", "-N", FreshPath);

            var intended = ReviewReadOnly(sandbox, repository, repository.Folder, "review", "--unstaged");

            Assert.True(intended.ExitCode == 1, Describe("the review after git add -N", intended));
            Assert.Equal(new string[] { BlockFresh }, FindingPlaces(intended.Output));

            repository.Git("add", FreshPath);

            var unstaged = ReviewReadOnly(sandbox, repository, repository.Folder, "review", "--unstaged");
            var staged = Review(sandbox, repository.Folder, "review", "--staged");

            Assert.True(unstaged.ExitCode == 0, Describe("the unstaged review after git add", unstaged));
            Assert.Empty(FindingPlaces(unstaged.Output));
            Assert.True(staged.ExitCode == 1, Describe("the staged review after git add", staged));
            Assert.Equal(new string[] { BlockFresh }, FindingPlaces(staged.Output));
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
    /// The acceptance fixture: A committed, B staged, C on disk only, an unchanged sibling and a new file, all breaking the rule.
    /// </summary>
    private static SandboxRepository PartlyStagedRepository(GitSandbox sandbox, string name)
    {
        var repository = CommittedRepository(sandbox, name);

        repository.Write(OrderPath, OrderStaged);
        repository.Git("add", OrderPath);
        repository.Write(OrderPath, OrderWorking);
        repository.Write(FreshPath, Fresh);

        return repository;
    }

    private static void MakeConflictOnSibling(GitSandbox sandbox, SandboxRepository repository)
    {
        repository.Git("checkout", "-q", "-b", "other");
        repository.Write(SiblingPath, ReviewSources.Class("Sibling", MethodB));
        repository.Commit("other side");
        repository.Git("checkout", "-q", "main");
        repository.Write(SiblingPath, ReviewSources.Class("Sibling", MethodC));
        repository.Commit("this side");

        var merge = sandbox.RunGit(repository.Folder, "merge", "-q", "other");

        Assert.NotEqual(0, merge.ExitCode);
        Assert.Contains(SiblingPath, repository.Git("ls-files", "--unmerged"), StringComparison.Ordinal);
    }

    /// <summary>
    /// Runs the program as a user would: git's optional locks are not switched off for it.
    /// </summary>
    private static ProcessResult Review(GitSandbox sandbox, string folder, params string[] arguments)
    {
        var environment = new Dictionary<string, string>(StringComparer.Ordinal) { ["GIT_OPTIONAL_LOCKS"] = null };

        return sandbox.RunProgramWith(folder, environment, arguments);
    }

    /// <summary>
    /// Runs the program and fails the test when the index, the refs, the objects or any working file changed.
    /// </summary>
    private static ProcessResult ReviewReadOnly(GitSandbox sandbox, SandboxRepository repository, string folder, params string[] arguments)
    {
        var skipped = new string[] { GitFolderName };
        var before = RepositoryState(repository, skipped);

        var result = Review(sandbox, folder, arguments);

        var after = RepositoryState(repository, skipped);

        Assert.Equal(before, after);

        return result;
    }

    /// <summary>
    /// The bytes of the index, HEAD and packed refs, every file under refs and under objects, and every working file outside
    /// the skipped paths, each with its SHA-256, read straight from disk without git.
    /// </summary>
    private static string RepositoryState(SandboxRepository repository, IReadOnlyList<string> skipped)
    {
        var git = Path.Combine(repository.Folder, GitFolderName);
        var state = new StringBuilder();

        state.Append("index ").Append(HashOf(Path.Combine(git, "index"))).Append('\n');
        state.Append("HEAD ").Append(HashOf(Path.Combine(git, "HEAD"))).Append('\n');
        state.Append("packed-refs ").Append(HashOf(Path.Combine(git, "packed-refs"))).Append('\n');
        AppendFiles(state, "ref", Path.Combine(git, "refs"), new string[0]);
        AppendFiles(state, "object", Path.Combine(git, "objects"), new string[0]);
        AppendFiles(state, "source", repository.Folder, skipped);

        return state.ToString();
    }

    private static void AppendFiles(StringBuilder state, string label, string folder, IReadOnlyList<string> skipped)
    {
        if(!Directory.Exists(folder))
            return;

        var files = new List<string>();

        foreach(var path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(folder, path).Replace('\\', '/');

            if(!IsSkipped(relative, skipped))
                files.Add(relative);
        }

        files.Sort(string.CompareOrdinal);
        foreach(var file in files)
        {
            state.Append(label).Append(' ').Append(file).Append(' ').Append(HashOf(Path.Combine(folder, file))).Append('\n');
        }
    }

    private static bool IsSkipped(string relative, IReadOnlyList<string> skipped)
    {
        foreach(var path in skipped)
        {
            if(string.CompareOrdinal(relative, path) == 0)
                return true;

            if(relative.StartsWith(path + "/", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static string HashOf(string path)
    {
        return File.Exists(path) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))) : "absent";
    }

    /// <summary>
    /// Each finding line of the plain text, as its path, its line and its severity and rule, in path order.
    /// </summary>
    private static List<string> FindingPlaces(string output)
    {
        var places = new List<string>();

        foreach(var line in TextPieces.LinesOf(output.ReplaceLineEndings("\n")))
        {
            var text = line.AsSpan();
            var marker = text.IndexOf("): ".AsSpan());

            if(marker < 0)
                continue;

            var rest = text.Slice(marker + 3);
            var isFinding = rest.StartsWith("error ".AsSpan()) || rest.StartsWith("warning ".AsSpan());

            if(!isFinding)
                continue;

            var open = text.IndexOf('(');
            var comma = text.Slice(open + 1).IndexOf(',');
            var number = int.Parse(text.Slice(open + 1, comma), CultureInfo.InvariantCulture);

            places.Add(Place(text.Slice(0, open).ToString(), number, rest.Slice(0, rest.IndexOf(':')).ToString()));
        }

        places.Sort(string.CompareOrdinal);

        return places;
    }

    /// <summary>
    /// Each result of the SARIF run in the same form as <see cref="FindingPlaces" />.
    /// </summary>
    private static List<string> SarifPlaces(SarifRun run)
    {
        var places = new List<string>();

        foreach(var result in run.Results)
        {
            var location = Assert.Single(result.Locations).PhysicalLocation;

            Assert.Equal("%SRCROOT%", location.ArtifactLocation.UriBaseId);
            places.Add(Place(location.ArtifactLocation.Uri, location.Region.StartLine, result.Level + " " + result.RuleId));
        }

        places.Sort(string.CompareOrdinal);

        return places;
    }

    private static string Place(string path, int line, string severityAndRule)
    {
        return path + ":" + line.ToString(CultureInfo.InvariantCulture) + " " + severityAndRule;
    }

    private static SarifLog ReadLog(string report)
    {
        return Assert.IsType<SarifLog>(JsonSerializer.Deserialize(report, SarifJsonContext.Default.SarifLog));
    }

    private static string DescribeCoverage(SarifRun run)
    {
        var text = new StringBuilder();

        foreach(var entry in run.Properties.Coverage.Entries)
        {
            text.Append(entry.What).Append(": ").Append(entry.Status).Append(", ").Append(entry.Reason).Append('\n');
        }

        return text.ToString();
    }

    private static void AssertNoPathOf(string folder, string report)
    {
        // Windows file paths in serialized logs may differ in drive-letter or directory casing.
        Assert.DoesNotContain(folder, report, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(folder.Replace('\\', '/'), report, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(folder.Replace("\\", "\\\\", StringComparison.Ordinal), report, StringComparison.OrdinalIgnoreCase);
    }

    private static string Describe(string what, ProcessResult result)
    {
        return $"{what} ended with {result.ExitCode}:{Environment.NewLine}{result.Output}{result.Error}";
    }
}