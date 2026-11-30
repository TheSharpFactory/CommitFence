using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Git;
using CF.Core.Changes;
using CF.Core.Collections;
using CF.Core.Ports;
using CF.Core.Setup;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The review on real git and the real program: a push through the team's hook, the staged content, and the private
/// copy that is reused. These start git and, for the first two, a real build.
/// </summary>
public sealed class RealGitReviewTests
{
    private static string LeftOutLine { get; } = "This review made no build: it left out the .editorconfig diagnostics, the compiler's errors and warnings, the rules that read a project's build settings, the structure rules, and whether a const field is needed as a constant.";
    private static string HistoryFileName { get; } = "history.jsonl";
    private static readonly string _clean = ReviewSources.Class("Core", ReviewSources.Add);
    private static readonly string _cleanAndMore = ReviewSources.Class("Core", ReviewSources.Add, ReviewSources.Twice);
    private static readonly string _breach = ReviewSources.Class("Core", ReviewSources.Add, ReviewSources.SignBad);
    private static readonly string _fixed = ReviewSources.Class("Core", ReviewSources.Add, ReviewSources.SignOk);
    private static readonly string[] _expectedUnstagedPaths = new string[] { "src/Billing/Invoice.cs", "src/Billing/Totals.cs" };

    /// <summary>
    /// Installing the team hook judges all pushed commits against HEAD while leaving remote refs and local developer state intact on failure.
    /// </summary>
    [Fact]
    public void TeamHookJudgesAllProposedRefsFromCommits()
    {
        using(var sandbox = new GitSandbox())
        {
            sandbox.InstallProgram();
            var repository = sandbox.CreateRepository("team");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("src/Core.cs", _clean));
            repository.InstallTeamHook();
            repository.Commit("initial");
            repository.Git("push", "-q", "--no-verify", "origin", "main");

            // a clean update goes through the hook and the remote follows
            repository.Write("src/Core.cs", _cleanAndMore);
            var cleanTip = repository.Commit("a clean change");
            var cleanPush = sandbox.RunGit(repository.Folder, "push", "origin", "main");

            Assert.Equal(0, cleanPush.ExitCode);
            Assert.Equal("refs/heads/main " + cleanTip, repository.RemoteRefs());

            // a clean new branch and a breaking change to main are proposed together; the breach is then fixed on disk only
            repository.Git("checkout", "-q", "-b", "clean-topic");
            repository.Write("src/Core.cs", ReviewSources.Class("Core", ReviewSources.Add, ReviewSources.Twice, ReviewSources.SignOk));
            repository.Commit("a clean branch");
            repository.Git("checkout", "-q", "main");
            repository.Write("src/Core.cs", _breach);
            repository.Commit("a breaking change");
            repository.LeaveWorkInProgress();
            repository.Write("src/Core.cs", _fixed);
            var remoteBefore = repository.RemoteRefs();
            var stateBefore = repository.CaptureDeveloperState();

            var push = sandbox.RunGitWith(repository.Folder, new Dictionary<string, string>(StringComparer.Ordinal) { ["GIT_INDEX_FILE"] = Path.Combine(sandbox.Root, "no-such-index") }, "push", "origin", "main", "clean-topic");

            var text = push.Output + push.Error;

            Assert.NotEqual(0, push.ExitCode);
            var location = $"src/Core.cs({ReviewSources.LineOf(_breach, "if(x > 0)")},";

            Assert.True(text.Contains(location, StringComparison.Ordinal), $"Expected a finding at {location} in the push output:{Environment.NewLine}{text}");
            Assert.Contains("TEAM010", text, StringComparison.Ordinal);
            Assert.Contains("refs/heads/main", text, StringComparison.Ordinal);
            Assert.Contains("refs/heads/clean-topic", text, StringComparison.Ordinal);
            Assert.Equal(remoteBefore, repository.RemoteRefs());
            Assert.Equal(stateBefore, repository.CaptureDeveloperState());

            AssertOnlyTheHistoryIsKept(sandbox.DataFolder);
        }
    }

    /// <summary>
    /// A push of two refs, one whose tree is the working folder's and one that is not checked out, each with a breach: both are
    /// reported, the push review makes no build and leaves no folder in the data folder, and the review says that the file of
    /// the ref that is not checked out was judged as git holds it.
    /// </summary>
    [Fact]
    public void APushOfTwoRefsJudgesTheOneNotCheckedOutFromWhatGitHolds()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("two-refs");
            var topicSource = ReviewSources.Class("Topic", ReviewSources.Add, ReviewSources.SignBad);

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("src/Core.cs", _clean));
            var initial = repository.Commit("initial");

            repository.Git("checkout", "-q", "-b", "topic");
            repository.Write("src/Topic.cs", topicSource);
            var topicTip = repository.Commit("a breach on the branch that is not checked out");
            repository.Git("checkout", "-q", "main");
            repository.Write("src/Core.cs", _breach);
            var mainTip = repository.Commit("a breach on the branch that is checked out");
            var input = $"refs/heads/main {mainTip} refs/heads/main {initial}\nrefs/heads/topic {topicTip} refs/heads/topic {initial}\n";
            var arguments = new List<string> { "review", "--hook", "pre-push", "origin", repository.Remote };

            var review = sandbox.Execute(new ProcessRequest
            {
                FileName = GitSandbox.ProgramPath,
                Arguments = arguments,
                WorkingFolder = repository.Folder,
                Environment = new Dictionary<string, string>(StringComparer.Ordinal),
                StandardInput = input,
                TimeLimit = TimeSpan.FromMinutes(10)
            });

            Assert.True(review.ExitCode == 1, $"Expected the push review to block with two findings, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains($"src/Core.cs({ReviewSources.LineOf(_breach, "if(x > 0)")},", review.Output, StringComparison.Ordinal);
            Assert.Contains($"src/Topic.cs({ReviewSources.LineOf(topicSource, "if(x > 0)")},", review.Output, StringComparison.Ordinal);
            Assert.Contains("1 file was judged as git holds it", review.Output, StringComparison.Ordinal);
            Assert.Contains(ReviewSources.ChangeReviewLeftOut, review.Output, StringComparison.Ordinal);
            AssertOnlyTheHistoryIsKept(sandbox.DataFolder);
        }
    }

    /// <summary>
    /// Empty or renamed C# files with no diff hunks still trigger file-level rules without invoking type-level rules on unchanged bodies.
    /// </summary>
    /// <param name="rename">True to rename an existing file; false to add an empty file.</param>
    /// <param name="changedPath">The relative path created or renamed to.</param>
    /// <param name="expectedRule">The file-level rule expected to block the push.</param>
    [Theory]
    [InlineData(false, "Empty.cs", "FILETYPES")]
    [InlineData(true, "Order.tmp.cs", "FILENAME")]
    public void PrePushReviewsFileRulesOnChangesWithoutHunks(bool rename, string changedPath, string expectedRule)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("without-hunks");
            var rules = ReviewSources.Settings(
                                     /*lang=json,strict*/
                                     """{"id":"FILETYPES","language":"csharp","for":"file","severity":"block","title":"Declare a type","require":{"typesInFile":{"atLeast":1}}}""",
                                     /*lang=json,strict*/
                                     """{"id":"FILENAME","language":"csharp","for":"file","severity":"block","title":"Avoid temporary names","where":{"name":{"matches":"*.tmp.cs"}},"forbid":true}""",
                                     /*lang=json,strict*/
                                     """{"id":"CLASSNAME","language":"csharp","for":"class","severity":"block","title":"Keep the original class name","require":{"name":"Original"}}""");

            repository.WriteProject(rules, new FileText("Order.cs", "class Order {}\n"));
            var before = repository.Commit("initial");

            if(rename)
            {
                repository.Git("mv", "Order.cs", changedPath);
            }
            else
            {
                repository.Write(changedPath, string.Empty);
            }

            var after = repository.Commit("change without hunks");
            var arguments = new List<string> { "review", "--hook", "pre-push", "origin", repository.Remote };
            var input = $"refs/heads/main {after} refs/heads/main {before}\n";
            var review = sandbox.Execute(new ProcessRequest
            {
                FileName = GitSandbox.ProgramPath,
                Arguments = arguments,
                WorkingFolder = repository.Folder,
                Environment = new Dictionary<string, string>(StringComparer.Ordinal),
                StandardInput = input,
                TimeLimit = TimeSpan.FromMinutes(10)
            });

            Assert.True(review.ExitCode == 1, $"Expected {expectedRule} to block {changedPath}, but the review exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains(changedPath + "(1,", review.Output, StringComparison.Ordinal);
            Assert.Contains(expectedRule, review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("CLASSNAME", review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Running <c>review --staged</c> judges the staged index contents without altering unstaged, untracked, or stashed work.
    /// </summary>
    [Fact]
    public void StagedReviewUsesAndPreservesTheIndex()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("staged");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("src/Core.cs", _clean));
            repository.Commit("initial");
            repository.LeaveWorkInProgress();
            repository.Write("src/Core.cs", _breach);
            repository.Git("add", "src/Core.cs");
            repository.Write("src/Core.cs", _fixed);
            var stateBefore = repository.CaptureDeveloperState();

            var review = sandbox.RunProgram(repository.Folder, "review", "--staged");

            Assert.True(review.ExitCode == 1, $"Expected the staged review to block with a finding, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains($"src/Core.cs({ReviewSources.LineOf(_breach, "if(x > 0)")},", review.Output, StringComparison.Ordinal);
            Assert.Contains("TEAM010", review.Output, StringComparison.Ordinal);
            Assert.Contains(LeftOutLine, review.Output, StringComparison.Ordinal);
            Assert.Equal(stateBefore, repository.CaptureDeveloperState());

            if(Directory.Exists(sandbox.DataFolder))
                Assert.Empty(Directory.GetDirectories(sandbox.DataFolder));
        }
    }

    /// <summary>
    /// A range whose head commit holds a breach while the file on disk is fixed: the review makes no build and reads the
    /// working folder, but a file the working folder holds in another version than the head commit is judged from the text
    /// git holds, so the breach is reported at the commit's line; the review says so, leaves no folder in the data folder and
    /// leaves the developer's work as it was.
    /// </summary>
    [Fact]
    public void ARangeReviewJudgesTheCommitWhenTheFileOnDiskWasFixedAfterwards()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("range-fixed");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("src/Core.cs", _clean));
            var baseCommit = repository.Commit("initial");

            repository.Write("src/Core.cs", _breach);
            repository.Commit("a breaking change");
            repository.LeaveWorkInProgress();
            repository.Write("src/Core.cs", _fixed);
            var stateBefore = repository.CaptureDeveloperState();

            var review = sandbox.RunProgram(repository.Folder, "review", "--base", baseCommit, "--head", "HEAD");

            Assert.True(review.ExitCode == 1, $"Expected the range review to block with a finding, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains($"src/Core.cs({ReviewSources.LineOf(_breach, "if(x > 0)")},", review.Output, StringComparison.Ordinal);
            Assert.Contains("TEAM010", review.Output, StringComparison.Ordinal);
            Assert.Contains("1 file was judged as git holds it", review.Output, StringComparison.Ordinal);
            Assert.Contains(LeftOutLine, review.Output, StringComparison.Ordinal);
            Assert.Equal(stateBefore, repository.CaptureDeveloperState());

            if(Directory.Exists(sandbox.DataFolder))
                Assert.Empty(Directory.GetDirectories(sandbox.DataFolder));
        }
    }

    /// <summary>
    /// A staged review that was not asked quick is the same review as with <c>--quick</c>: the same findings and the same exit code.
    /// </summary>
    [Fact]
    public void AStagedReviewReportsWhatTheQuickOneReports()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("staged-same");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("src/Core.cs", _clean));
            repository.Commit("initial");
            repository.Write("src/Core.cs", _breach);
            repository.Git("add", "src/Core.cs");

            var plain = sandbox.RunProgram(repository.Folder, "review", "--staged");
            var quick = sandbox.RunProgram(repository.Folder, "review", "--staged", "--quick");

            Assert.True(plain.ExitCode == 1, $"Expected the staged review to block with a finding, but it exited with {plain.ExitCode}:{Environment.NewLine}{plain.Output}{plain.Error}");
            Assert.Equal(quick.ExitCode, plain.ExitCode);
            Assert.Equal(FindingLines(quick.Output), FindingLines(plain.Output));
            Assert.Contains("TEAM010", plain.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Restaging the same file updates the resolved index tree hash even when the list of staged paths stays the same.
    /// </summary>
    [Fact]
    public void StagingTheSameFileAgainChangesWhatTheIndexIsKnownBy()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("restaged");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("src/Core.cs", _clean));
            repository.Commit("initial");
            var git = new GitCommandLine(sandbox.Runner);
            var finder = new StagedScopeFinder(git, git);

            repository.Write("src/Core.cs", _cleanAndMore);
            repository.Git("add", "src/Core.cs");
            var clean = finder.Find(repository.Folder);

            repository.Write("src/Core.cs", _breach);
            repository.Git("add", "src/Core.cs");
            var restaged = finder.Find(repository.Folder);

            // the same path is staged, so a list of paths cannot tell the two states apart; the trees can
            Assert.Equal(clean.Staged, restaged.Staged);
            Assert.NotEqual(clean.IndexTree, restaged.IndexTree);
            Assert.Equal(repository.Git("write-tree").Trim(), restaged.IndexTree);
            Assert.Equal(repository.Git("rev-parse", "HEAD^{tree}").Trim(), restaged.BaseTree);
            Assert.Equal(clean.BaseTree, restaged.BaseTree);
        }
    }

    /// <summary>
    /// An untracked directory's files are enumerated individually in <c>UnstagedFiles</c>.
    /// </summary>
    [Fact]
    public void ANewFolderIsCountedFileByFileInTheFilesChangedButNotStaged()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("untracked");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.Team010), new FileText("src/Core.cs", _clean));
            repository.Commit("initial");
            var git = new GitCommandLine(sandbox.Runner);
            var finder = new StagedScopeFinder(git, git);

            repository.Write("src/Billing/Invoice.cs", _clean);
            repository.Write("src/Billing/Totals.cs", _clean);

            var answer = finder.Find(repository.Folder);

            Assert.Empty(answer.Staged);
            Assert.Equal(2, answer.UnstagedCount);

            var paths = new List<string>(answer.UnstagedFiles.Count);

            foreach(var file in answer.UnstagedFiles)
            {
                paths.Add(file.Path);
            }

            StableSort.Sort(paths, string.CompareOrdinal);
            Assert.Equal(_expectedUnstagedPaths, paths);
            foreach(var file in answer.UnstagedFiles)
            {
                Assert.True(file.IsNew);
            }
        }
    }

    /// <summary>
    /// Running <c>rules</c>, <c>settings</c>, and <c>structure</c> commands from a subdirectory reads and updates the repository root.
    /// </summary>
    [Fact]
    public void SettingsCommandsUseTheRepositoryRootFromASubfolder()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("settings");

            repository.Write("commitfence.json", ReviewSources.Settings(ReviewSources.Team010));
            repository.Write("src/custom.json", ReviewSources.Settings());
            var folder = Path.Combine(repository.Folder, "src");

            Assert.Contains("TEAM010", sandbox.RunProgram(folder, "rules", "list").Output, StringComparison.Ordinal);
            Assert.DoesNotContain("TEAM010", sandbox.RunProgram(folder, "rules", "list", "--settings", "custom.json").Output, StringComparison.Ordinal);
            Assert.Equal(0, sandbox.RunProgram(folder, "settings", "set", "strictness", "strict").ExitCode);
            Assert.Contains("Strictness: Strict", sandbox.RunProgram(folder, "settings", "show").Output, StringComparison.Ordinal);
            Assert.Equal(0, sandbox.RunProgram(folder, "structure", "set", "add-module", "Core").ExitCode);
            Assert.Contains("Core", sandbox.RunProgram(folder, "structure", "show").Output, StringComparison.Ordinal);
            Assert.False(File.Exists(Path.Combine(folder, "commitfence.json")));
        }
    }

    /// <summary>
    /// Push scope resolution prefers <c>branch.&lt;name&gt;.pushRemote</c>, then <c>remote.pushDefault</c>, then the configured upstream.
    /// </summary>
    [Fact]
    public void PushScopeChoosesTheConfiguredRemoteBeforeTheUpstream()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("push-remote");

            repository.Write("src/Core.cs", _clean);
            var published = repository.Commit("published");

            repository.Write("src/Core.cs", _breach);
            var tip = repository.Commit("outgoing");

            repository.Git("remote", "add", "fork", "unused-fork");
            repository.Git("remote", "add", "backup", "unused-backup");
            repository.Git("config", "branch.main.remote", "origin");
            repository.Git("config", "branch.main.merge", "refs/heads/integration");
            repository.Git("update-ref", "refs/remotes/origin/integration", tip);
            repository.Git("update-ref", "refs/remotes/fork/main", published);
            repository.Git("config", "remote.pushDefault", "backup");
            repository.Git("config", "branch.main.pushRemote", "fork");
            var finder = new PushScopeFinder(new GitCommandLine(sandbox.Runner));

            var fork = finder.Find(repository.Folder);

            Assert.Equal("fork", fork.Scope.RemoteName);
            var forkRef = Assert.Single(fork.Scope.PushedRefs.Refs);

            Assert.Equal("refs/heads/main", forkRef.RemoteRef);
            Assert.Equal(published, forkRef.RemoteObject);

            repository.Git("config", "--unset", "branch.main.pushRemote");
            Assert.Equal("backup", finder.Find(repository.Folder).Scope.RemoteName);

            repository.Git("config", "--unset", "remote.pushDefault");
            repository.Git("config", "push.default", "upstream");
            var upstream = finder.Find(repository.Folder);

            Assert.Equal("origin", upstream.Scope.RemoteName);
            Assert.Equal("refs/heads/integration", Assert.Single(upstream.Scope.PushedRefs.Refs).RemoteRef);

            repository.Git("config", "--unset", "push.default");
            repository.Git("branch", "topic", published);
            repository.Git("config", "branch.topic.pushRemote", "fork");
            var topic = finder.Find(repository.Folder, "refs/heads/topic");

            Assert.Equal("fork", topic.Scope.RemoteName);
            var topicRef = Assert.Single(topic.Scope.PushedRefs.Refs);

            Assert.Equal("refs/heads/topic", topicRef.LocalRef);
            Assert.Equal(published, topicRef.LocalObject);
            Assert.Equal("main", repository.Git("branch", "--show-current"));
        }
    }

    /// <summary>
    /// Push scope honors git's <c>push.default</c> modes when the current branch tracks a differently named upstream branch.
    /// </summary>
    /// <param name="pushDefault">The <c>push.default</c> configuration value, or null when unset.</param>
    /// <param name="pushes">Whether the push configuration resolves to a ref.</param>
    /// <param name="remoteObjectIs">Which commit (<c>tip</c> or <c>published</c>) is expected as the remote base.</param>
    [Theory]
    [InlineData(null, false, "published")]
    [InlineData("simple", false, "published")]
    [InlineData("matching", false, "published")]
    [InlineData("nothing", false, "published")]
    [InlineData("current", true, "published")]
    [InlineData("upstream", true, "tip")]
    [InlineData("tracking", true, "tip")]
    public void PushScopeFollowsPushDefaultForABranchThatFollowsAnotherName(string pushDefault, bool pushes, string remoteObjectIs)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("push-default");

            repository.Write("src/Core.cs", _clean);
            var published = repository.Commit("published");

            repository.Write("src/Core.cs", _breach);
            var tip = repository.Commit("outgoing");

            repository.Git("config", "branch.main.remote", "origin");
            repository.Git("config", "branch.main.merge", "refs/heads/integration");
            repository.Git("update-ref", "refs/remotes/origin/integration", tip);
            repository.Git("update-ref", "refs/remotes/origin/main", published);
            if(pushDefault != null)
                repository.Git("config", "push.default", pushDefault);
            var finder = new PushScopeFinder(new GitCommandLine(sandbox.Runner));

            var answer = finder.Find(repository.Folder);

            Assert.Equal(pushes, answer.HasPush);
            if(!pushes)
            {
                Assert.Contains("refuse", answer.Reason, StringComparison.Ordinal);
                return;
            }

            var pushed = Assert.Single(answer.Scope.PushedRefs.Refs);

            Assert.Equal(string.CompareOrdinal(pushDefault, "current") == 0 ? "refs/heads/main" : "refs/heads/integration", pushed.RemoteRef);
            Assert.Equal(string.CompareOrdinal(remoteObjectIs, "tip") == 0 ? tip : published, pushed.RemoteObject);
        }
    }

    /// <summary>
    /// The installed pre-push hook line prints a setup hint when <c>commitfence.path</c> is missing or invalid and forwards the program exit code when valid.
    /// </summary>
    /// <param name="setting">Whether <c>commitfence.path</c> is missing, wrong, or right.</param>
    [Theory]
    [InlineData("missing")]
    [InlineData("wrong")]
    [InlineData("right")]
    public void HookExplainsAMissingProgramAndPropagatesItsExitCode(string setting)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("hook-line");

            repository.Write(".git/hooks/pre-push", "#!/bin/sh\n" + HookLine.PrePush + "\nexit 0\n");
            repository.Write("stub", "#!/bin/sh\nprintf '%s\\n' \"$@\"\nexit 7\n");
            SetExecutable(Path.Combine(repository.Folder, ".git", "hooks", "pre-push"));
            var program = Path.Combine(repository.Folder, "stub");

            SetExecutable(program);
            if(string.CompareOrdinal(setting, "missing") != 0)
                repository.Git("config", HookLine.PathSetting, (string.CompareOrdinal(setting, "right") == 0 ? program : program + "-missing").Replace('\\', '/'));

            var result = sandbox.RunGit(repository.Folder, "hook", "run", "pre-push", "--", "origin", "remote-url");

            if(string.CompareOrdinal(setting, "right") == 0)
            {
                Assert.Equal(7, result.ExitCode);
                Assert.Equal("review\n--hook\npre-push\norigin\nremote-url", (result.Output + result.Error).Trim().Replace("\r\n", "\n", StringComparison.Ordinal));
            }
            else
            {
                Assert.Equal(1, result.ExitCode);
                Assert.Contains("CommitFence is not set up on this machine: run commitfence install from the folder you unpacked it to.", result.Error, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// Reusing an existing private snapshot restores edited or deleted tracked files to the exact reviewed tree.
    /// </summary>
    [Fact]
    public void ReusingSnapshotRestoresTrackedContent()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("snapshot");

            repository.Write("a.txt", "committed a\n");
            repository.Write("b.txt", "committed b\n");
            repository.Write("sub/c.txt", "committed c\n");
            repository.Commit("initial");
            var tree = repository.Git("rev-parse", "HEAD^{tree}");
            var data = new FolderOfTest(Path.Combine(sandbox.Root, "private-copies"));
            var location = new GitCommandLine(sandbox.Runner).FindRepository(repository.Folder);
            var store = new GitSnapshotStore(sandbox.Runner, data);

            var folder = store.MoveTo(location, tree);

            Assert.Equal("committed a\n", File.ReadAllText(Path.Combine(folder, "a.txt")));
            File.WriteAllText(Path.Combine(folder, "a.txt"), "edited and longer than it was\n");
            File.Delete(Path.Combine(folder, "b.txt"));

            var again = store.MoveTo(location, tree);

            Assert.Equal(folder, again);
            Assert.Equal("committed a\n", File.ReadAllText(Path.Combine(again, "a.txt")));
            Assert.Equal("committed b\n", File.ReadAllText(Path.Combine(again, "b.txt")));
            Assert.Equal("committed c\n", File.ReadAllText(Path.Combine(again, "sub", "c.txt")));
        }
    }

    /// <summary>
    /// A push review is recorded in the history of reviews and keeps nothing else: the data folder holds the one folder of the
    /// repository (the files of the install beside it do not count), and that folder holds the history file alone (no private copy, no lock, no judgment of layers).
    /// </summary>
    private static void AssertOnlyTheHistoryIsKept(string dataFolder)
    {
        var folder = Assert.Single(Directory.GetDirectories(dataFolder));

        Assert.Empty(Directory.GetDirectories(folder));

        var file = Assert.Single(Directory.GetFiles(folder));

        Assert.Equal(HistoryFileName, Path.GetFileName(file));
    }

    private static void SetExecutable(string path)
    {
        if(!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private static List<string> FindingLines(string output)
    {
        var lines = new List<string>();

        foreach(var range in output.AsSpan().EnumerateLines())
        {
            if(range.IndexOf("TEAM010", StringComparison.Ordinal) >= 0)
                lines.Add(range.ToString());
        }

        return lines;
    }
}