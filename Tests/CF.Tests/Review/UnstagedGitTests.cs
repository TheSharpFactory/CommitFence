using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CF.Adapters.Git;
using CF.Core.Changes;
using CF.Core.Ports;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The whole discovery of unstaged changes, on real git: the conflict check first, the tracked files that differ from the
/// active index, the files git neither tracks nor ignores, what is left out and why, and a repository whose index, refs and
/// objects stay byte for byte as they were.
/// </summary>
public sealed class UnstagedGitTests
{
    private readonly List<string> _leftOut = new List<string>();

    private static string Eight { get; } = Text("one", "two", "three", "four", "five", "six", "seven", "eight");

    private static string Text(params string[] lines)
    {
        return string.Join("\n", lines) + "\n";
    }

    private static string LanguageOf(string path)
    {
        return path.EndsWith(".cs", StringComparison.Ordinal) ? "csharp" : null;
    }

    private static string IndexOf(SandboxRepository repository)
    {
        return Path.Combine(repository.Folder, ".git", "index");
    }

    private static RepositoryLocation LocationOf(SandboxRepository repository)
    {
        return new RepositoryLocation(repository.Folder, Path.Combine(repository.Folder, ".git"));
    }

    private static UnstagedChangeList Read(IProcessRunner runner, SandboxRepository repository, string indexFile)
    {
        return new UnstagedGitChanges(runner).Read(LocationOf(repository), indexFile, LanguageOf);
    }

    private static UnstagedChangeList Read(GitSandbox sandbox, SandboxRepository repository)
    {
        return Read(sandbox.Runner, repository, IndexOf(repository));
    }

    /// <summary>
    /// The discovery of a caller that leaves <c>src/Gen</c> out; <see cref="_leftOut" /> gets the paths it left out.
    /// </summary>
    private UnstagedChangeList ReadWithoutGenerated(IProcessRunner runner, SandboxRepository repository)
    {
        return new UnstagedGitChanges(runner).Read(LocationOf(repository), IndexOf(repository), LanguageOf, LeavesOut);
    }

    /// <summary>
    /// What git said when that discovery failed; empty when it did not.
    /// </summary>
    private string GitFailureWithoutGenerated(IProcessRunner runner, SandboxRepository repository)
    {
        try
        {
            ReadWithoutGenerated(runner, repository);
        }
        catch(GitException exception)
        {
            return exception.Message;
        }

        return string.Empty;
    }

    /// <summary>
    /// Whether a path lies in the folder left out. As in a review, a folder, given with a slash at its end, is not counted.
    /// </summary>
    private bool LeavesOut(string path)
    {
        if(!path.StartsWith("src/Gen/", StringComparison.Ordinal))
            return false;

        if(!path.EndsWith('/'))
            _leftOut.Add(path);

        return true;
    }

    private static ChangedFile FileOf(UnstagedChangeList list, string path)
    {
        foreach(var file in list.Files)
        {
            if(string.CompareOrdinal(file.Path, path) == 0)
                return file;
        }

        return null;
    }

    /// <summary>
    /// Each file as <c>path status lines</c>, such as <c>src/A.cs Modified 3-3</c> or <c>src/B.cs Added whole</c>.
    /// </summary>
    private static List<string> Describe(UnstagedChangeList list)
    {
        var rows = new List<string>();

        foreach(var file in list.Files)
        {
            rows.Add(file.Path + " " + file.Status + " " + DescribeLines(file.ChangedLines));
        }

        return rows;
    }

    private static string DescribeLines(IReadOnlyList<LineRange> lines)
    {
        var words = new List<string>();

        foreach(var range in lines)
        {
            if(range.IsWholeFile)
            {
                words.Add("whole");
            }
            else if(range.IsRemovalPoint)
            {
                words.Add("after " + range.StartLine);
            }
            else
            {
                words.Add(range.StartLine + "-" + range.EndLine);
            }
        }

        return words.Count == 0 ? "none" : string.Join(",", words);
    }

    /// <summary>
    /// Every file of git's folder with a digest of its bytes: the index, the refs, the objects and the rest. Taken by reading
    /// the files, never by running git.
    /// </summary>
    private static string InventoryOf(string gitFolder)
    {
        var files = new List<string>();

        foreach(var path in Directory.EnumerateFiles(gitFolder, "*", SearchOption.AllDirectories))
        {
            files.Add(Path.GetRelativePath(gitFolder, path).Replace('\\', '/'));
        }

        files.Sort(StringComparer.Ordinal);

        var inventory = new StringBuilder();

        foreach(var file in files)
        {
            inventory.Append(file).Append(' ').Append(HashOf(Path.Combine(gitFolder, file))).Append('\n');
        }

        return inventory.ToString();
    }

    private static string InventoryOf(SandboxRepository repository)
    {
        return InventoryOf(Path.Combine(repository.Folder, ".git"));
    }

    private static string HashOf(string file)
    {
        return Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)));
    }

    private static List<string> CommandsOf(RecordingRunner runner)
    {
        var commands = new List<string>();

        foreach(var arguments in runner.Commands)
        {
            commands.Add(string.Join(' ', arguments));
        }

        return commands;
    }

    private static bool AnyCommandHas(RecordingRunner runner, string argument)
    {
        foreach(var arguments in runner.Commands)
        {
            if(arguments.Contains(argument))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The commands that asked git for a patch, which are the ones that read the files.
    /// </summary>
    private static List<List<string>> PatchCommandsOf(RecordingRunner runner)
    {
        var commands = new List<List<string>>();

        foreach(var arguments in runner.Commands)
        {
            if(arguments.Contains("-p"))
                commands.Add(arguments);
        }

        return commands;
    }

    /// <summary>
    /// Before the first commit there is no index: every file git does not ignore is one whole addition, in a new folder
    /// deep down too and empty too, with its language when one reads it and a fingerprint. No index is created and git's
    /// folder is not touched.
    /// </summary>
    [Fact]
    public void BeforeTheFirstCommitEveryNewFileIsOneWholeAddition()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("unborn");

            repository.Write("src/deep/er/New.cs", Text("class New", "{", "}"));
            repository.Write("src/Empty.cs", string.Empty);
            repository.Write("README.txt", "readme\n");
            repository.Write(".gitignore", "*.log\n");
            repository.Write("build.log", "ignored\n");
            var inventoryBefore = InventoryOf(repository);

            var list = Read(sandbox, repository);

            Assert.True(list.Succeeded, list.Failure);
            Assert.Equal(new string[] { ".gitignore Added whole", "README.txt Added whole", "src/Empty.cs Added whole", "src/deep/er/New.cs Added whole" }, Describe(list));
            Assert.Equal("csharp", FileOf(list, "src/deep/er/New.cs").Language);
            Assert.Null(FileOf(list, "README.txt").Language);

            foreach(var file in list.Files)
            {
                Assert.NotEqual(string.Empty, list.FingerprintOf(file.Path));
            }

            Assert.Empty(list.Notes);
            Assert.False(File.Exists(IndexOf(repository)));
            Assert.Equal(UnstagedGitDiff.IdentityOfIndex(IndexOf(repository)), list.IndexIdentity);
            Assert.Equal(inventoryBefore, InventoryOf(repository));
        }
    }

    /// <summary>
    /// Tracked changes and new files come in one list, in path order: an edit with its unstaged lines only, a deletion with
    /// none, an intent-to-add entry once, a new file whole. A file only staged, a file whose stamps alone changed and every
    /// ignored file are not in it, and git's folder is not touched.
    /// </summary>
    [Fact]
    public void TrackedAndNewFilesComeInOneListAndNothingElse()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("mixed");
            var stamped = Path.Combine(repository.Folder, "src", "Stamped.cs");

            repository.Write(".gitignore", Text("*.log", "bin/"));
            repository.Write("src/Edited.cs", Eight);
            repository.Write("src/Staged.cs", Eight);
            repository.Write("src/Stamped.cs", Eight);
            repository.Write("src/Gone.cs", Eight);
            repository.Commit("initial");
            repository.Write("src/Edited.cs", Eight.Replace("two", "TWO", StringComparison.Ordinal));
            repository.Git("add", "src/Edited.cs");
            repository.Write("src/Edited.cs", Eight.Replace("two", "TWO", StringComparison.Ordinal).Replace("six", "SIX", StringComparison.Ordinal));
            repository.Write("src/Staged.cs", Eight.Replace("one", "ONE", StringComparison.Ordinal));
            repository.Git("add", "src/Staged.cs");
            File.SetLastWriteTimeUtc(stamped, File.GetLastWriteTimeUtc(stamped).AddHours(1));
            File.Delete(Path.Combine(repository.Folder, "src", "Gone.cs"));
            repository.Write("src/Intent.cs", Text("class Intent", "{", "}"));
            repository.Git("add", "-N", "src/Intent.cs");
            repository.Write("src/New.cs", Text("class New", "{", "}"));
            repository.Write("notes.txt", "notes\n");
            repository.Write("trace.log", "ignored\n");
            repository.Write("bin/Out.cs", "ignored\n");
            repository.Write("secret.txt", "excluded\n");
            File.AppendAllText(Path.Combine(repository.Folder, ".git", "info", "exclude"), "secret.txt\n");
            var inventoryBefore = InventoryOf(repository);

            var list = Read(sandbox, repository);

            Assert.True(list.Succeeded, list.Failure);
            Assert.Equal(new string[] { "notes.txt Added whole", "src/Edited.cs Modified 6-6", "src/Gone.cs Deleted none", "src/Intent.cs Added whole", "src/New.cs Added whole" }, Describe(list));
            Assert.Empty(list.Notes);
            Assert.NotEqual(string.Empty, list.FingerprintOf("src/Edited.cs"));
            Assert.NotEqual(string.Empty, list.FingerprintOf("src/New.cs"));
            Assert.Equal(UnstagedGitDiff.IdentityOfIndex(IndexOf(repository)), list.IndexIdentity);
            Assert.Equal(inventoryBefore, InventoryOf(repository));
        }
    }

    /// <summary>
    /// A repository inside the working folder is left out with a note that names it, and nothing inside it is listed; a
    /// submodule, whose commit moved and whose folder has new and edited files, is not part of the list either.
    /// </summary>
    [Fact]
    public void NestedRepositoriesAndSubmodulesAreLeftOut()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("outer");
            var nested = Path.Combine(repository.Folder, "vendor", "inner");
            var submodule = Path.Combine(repository.Folder, "lib");

            Directory.CreateDirectory(submodule);
            sandbox.Git(submodule, "init");
            File.WriteAllText(Path.Combine(submodule, "Lib.cs"), Eight);
            sandbox.Git(submodule, "add", "Lib.cs");
            sandbox.Git(submodule, "commit", "-q", "-m", "inner");
            repository.Write("src/Main.cs", Eight);
            repository.Git("add", "src/Main.cs");
            repository.Git("update-index", "--add", "--cacheinfo", "160000," + sandbox.Git(submodule, "rev-parse", "HEAD") + ",lib");
            repository.Git("commit", "-q", "-m", "outer");
            File.WriteAllText(Path.Combine(submodule, "Lib.cs"), Eight.Replace("one", "ONE", StringComparison.Ordinal));
            sandbox.Git(submodule, "commit", "-q", "-a", "-m", "moved");
            File.WriteAllText(Path.Combine(submodule, "Lib.cs"), Eight.Replace("two", "TWO", StringComparison.Ordinal));
            File.WriteAllText(Path.Combine(submodule, "Added.cs"), Eight);
            Directory.CreateDirectory(nested);
            sandbox.Git(nested, "init");
            File.WriteAllText(Path.Combine(nested, "Inner.cs"), Eight);
            repository.Write("src/Outer.cs", Eight);

            Assert.Contains("vendor/inner/", repository.Git("ls-files", "--others", "--exclude-standard"), StringComparison.Ordinal);
            Assert.Contains("lib", repository.Git("diff-files", "--raw"), StringComparison.Ordinal);

            var list = Read(sandbox, repository);

            Assert.True(list.Succeeded, list.Failure);
            Assert.Equal(new string[] { "src/Outer.cs Added whole" }, Describe(list));
            Assert.Equal(new string[] { "The nested repository vendor/inner was not reviewed; it is a repository of its own." }, list.Notes);
        }
    }

    /// <summary>
    /// A conflict whose path sorts after a changed file, beside a new file, ends the discovery with its path before git is
    /// asked for any patch or any new file: the list has no file at all.
    /// </summary>
    [Fact]
    public void AConflictEndsTheDiscoveryBeforeAnyChangeIsRead()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("unmerged");

            repository.Write("a/Edited.cs", Eight);
            repository.Write("z/Clash.cs", Eight);
            repository.Commit("initial");
            repository.Git("checkout", "-q", "-b", "other");
            repository.Write("z/Clash.cs", Eight.Replace("one", "OTHER", StringComparison.Ordinal));
            repository.Commit("other");
            repository.Git("checkout", "-q", "main");
            repository.Write("z/Clash.cs", Eight.Replace("one", "MAIN", StringComparison.Ordinal));
            repository.Commit("main");
            var merge = sandbox.RunGit(repository.Folder, "merge", "-q", "other");

            Assert.NotEqual(0, merge.ExitCode);
            repository.Write("a/Edited.cs", Eight.Replace("seven", "SEVEN", StringComparison.Ordinal));
            repository.Write("a/New.cs", Eight);
            var inventoryBefore = InventoryOf(repository);
            var runner = new RecordingRunner(sandbox.Runner);

            var list = Read(runner, repository, IndexOf(repository));

            Assert.False(list.Succeeded);
            Assert.Equal(new string[] { "z/Clash.cs" }, list.UnmergedPaths);
            Assert.Contains("z/Clash.cs", list.Failure, StringComparison.Ordinal);
            Assert.Empty(list.Files);
            Assert.Single(runner.Commands);
            Assert.True(AnyCommandHas(runner, "--unmerged"), string.Join(" | ", CommandsOf(runner)));
            Assert.False(AnyCommandHas(runner, "diff-files"));
            Assert.False(AnyCommandHas(runner, "--others"));
            Assert.Equal(inventoryBefore, InventoryOf(repository));
        }
    }

    /// <summary>
    /// An alternate index is the one every command compares with: a change staged in it alone is not unstaged, and a file
    /// added to it alone is not new, while the repository's own index sees both. Neither index is rewritten.
    /// </summary>
    [Fact]
    public void AnAlternateIndexIsTheOneEveryCommandUses()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("alternate");
            var alternate = Path.Combine(sandbox.Root, "alternate-index");
            var useAlternate = new Dictionary<string, string>(StringComparer.Ordinal) { ["GIT_INDEX_FILE"] = alternate };

            repository.Write("src/Core.cs", Eight);
            repository.Commit("initial");
            File.Copy(IndexOf(repository), alternate);
            repository.Write("src/Core.cs", Eight.Replace("five", "FIVE", StringComparison.Ordinal));
            repository.Write("src/Added.cs", Eight);
            var staged = sandbox.RunGitWith(repository.Folder, useAlternate, "add", "src/Core.cs", "src/Added.cs");

            Assert.True(staged.ExitCode == 0, staged.Error);
            var ownBefore = HashOf(IndexOf(repository));
            var alternateBefore = HashOf(alternate);
            var runner = new RecordingRunner(sandbox.Runner);

            var throughAlternate = Read(runner, repository, alternate);
            var throughOwn = Read(sandbox, repository);

            Assert.True(throughAlternate.IsEmpty, throughAlternate.Failure);
            Assert.Equal(new string[] { "src/Added.cs Added whole", "src/Core.cs Modified 5-5" }, Describe(throughOwn));
            Assert.Equal(UnstagedGitDiff.IdentityOfIndex(alternate), throughAlternate.IndexIdentity);
            Assert.NotEqual(throughOwn.IndexIdentity, throughAlternate.IndexIdentity);
            Assert.True(runner.Commands.Count >= 3, string.Join(" | ", CommandsOf(runner)));
            Assert.Equal(runner.Commands.Count, runner.IndexFiles.Count);

            foreach(var index in runner.IndexFiles)
            {
                Assert.Equal(alternate, index);
            }

            Assert.Equal(ownBefore, HashOf(IndexOf(repository)));
            Assert.Equal(alternateBefore, HashOf(alternate));
        }
    }

    /// <summary>
    /// The program reviews what the active index leaves unstaged: both files break the rule in the working folder, each index
    /// has one of them staged, and the review reports only the other one. Both index files keep their original bytes.
    /// </summary>
    [Fact]
    public void TheProgramReportsWhatTheActiveIndexLeavesUnstaged()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("active");
            var alternate = Path.Combine(sandbox.Root, "alternate-index");
            var useOwn = new Dictionary<string, string>(StringComparer.Ordinal) { ["GIT_OPTIONAL_LOCKS"] = null };
            var useAlternate = new Dictionary<string, string>(useOwn, StringComparer.Ordinal) { ["GIT_INDEX_FILE"] = alternate };

            repository.Write("commitfence.json", ReviewSources.Settings(ReviewSources.Team010));
            repository.Write("src/Left.cs", ReviewSources.Class("Left", ReviewSources.Add));
            repository.Write("src/Right.cs", ReviewSources.Class("Right", ReviewSources.Add));
            repository.Commit("initial");
            File.Copy(IndexOf(repository), alternate);

            repository.Write("src/Left.cs", ReviewSources.Class("Left", ReviewSources.SignBad));
            repository.Write("src/Right.cs", ReviewSources.Class("Right", ReviewSources.SignBad));
            repository.Git("add", "src/Left.cs");
            var staged = sandbox.RunGitWith(repository.Folder, useAlternate, "add", "src/Right.cs");

            Assert.True(staged.ExitCode == 0, staged.Error);
            var ownBefore = HashOf(IndexOf(repository));
            var alternateBefore = HashOf(alternate);

            var throughOwn = sandbox.RunProgramWith(repository.Folder, useOwn, "review", "--unstaged");
            var throughAlternate = sandbox.RunProgramWith(repository.Folder, useAlternate, "review", "--unstaged");

            AssertBlocksOnly(throughOwn, "src/Right.cs", "src/Left.cs");
            AssertBlocksOnly(throughAlternate, "src/Left.cs", "src/Right.cs");
            Assert.Equal(ownBefore, HashOf(IndexOf(repository)));
            Assert.Equal(alternateBefore, HashOf(alternate));
        }
    }

    private static void AssertBlocksOnly(ProcessResult review, string reported, string staged)
    {
        Assert.True(review.ExitCode == 1, $"The review ended with {review.ExitCode}: {review.Output}{review.Error}");
        Assert.Contains(reported + "(7,9): error TEAM010", review.Output, StringComparison.Ordinal);
        Assert.Contains("1 of 1 files reviewed", review.Output, StringComparison.Ordinal);
        Assert.DoesNotContain(staged, review.Output, StringComparison.Ordinal);
    }

    /// <summary>
    /// An index that changes anywhere in the discovery, after the conflict check, during the tracked reading or during the
    /// listing of new files, fails the discovery: no list describes two indexes.
    /// </summary>
    /// <param name="command">The git argument after whose command the index is changed.</param>
    [Theory]
    [InlineData("--unmerged")]
    [InlineData("--raw")]
    [InlineData("--others")]
    public void AnIndexChangedDuringTheDiscoveryFailsIt(string command)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("racing");

            repository.Write("src/Core.cs", Eight);
            repository.Commit("initial");
            repository.Write("src/Core.cs", Eight.Replace("four", "FOUR", StringComparison.Ordinal));
            repository.Write("src/New.cs", Eight);
            var runner = new RecordingRunner(sandbox.Runner);

            runner.StageAfter(command, repository, "src/Later.cs");

            var list = Read(runner, repository, IndexOf(repository));

            Assert.True(runner.Staged, string.Join(" | ", CommandsOf(runner)));
            Assert.False(list.Succeeded);
            Assert.Contains("index changed", list.Failure, StringComparison.Ordinal);
            Assert.Empty(list.Files);
        }
    }

    /// <summary>
    /// A new link is never followed: a linked folder that git for Windows walks through, and a link to a file where the
    /// machine lets a program make one, are left out with a note that names them; the file beside them is listed.
    /// </summary>
    [Fact]
    public void ANewLinkIsNotFollowed()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("links");
            var outside = Path.Combine(sandbox.Root, "outside");
            var expectedLinks = new List<string>();

            Directory.CreateDirectory(outside);
            File.WriteAllText(Path.Combine(outside, "Outside.cs"), Eight);
            repository.Write("src/Real.cs", Eight);

            if(TestLink.TryFolderLink(Path.Combine(repository.Folder, "src", "linked"), outside))
                expectedLinks.Add("src/linked");

            if(TestLink.TryToFile(Path.Combine(repository.Folder, "src", "Pointer.cs"), Path.Combine(outside, "Outside.cs")))
                expectedLinks.Add("src/Pointer.cs");

            Assert.NotEmpty(expectedLinks);

            var list = Read(sandbox, repository);

            Assert.True(list.Succeeded, list.Failure);
            Assert.Equal(new string[] { "src/Real.cs Added whole" }, Describe(list));
            var note = Assert.Single(list.Notes);

            foreach(var link in expectedLinks)
            {
                Assert.Contains(link, note, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// New files whose names hold a pathspec's brackets, a space or letters outside ASCII are given with git's own path,
    /// as they are.
    /// </summary>
    [Fact]
    public void NewFilesKeepGitsPathAsItIs()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("paths");
            var paths = new List<string> { "src b/a[b].cs", "ünïcödé/Fïlé.cs", "src/*.cs" };

            if(OperatingSystem.IsWindows())
                paths.Remove("src/*.cs");

            foreach(var path in paths)
            {
                repository.Write(path, Eight);
            }

            var list = Read(sandbox, repository);
            var expected = new List<string>();

            foreach(var path in paths)
            {
                expected.Add(path + " Added whole");
            }

            expected.Sort(StringComparer.Ordinal);

            Assert.True(list.Succeeded, list.Failure);
            Assert.Equal(expected, Describe(list));
        }
    }

    /// <summary>
    /// Two discoveries of the same working folder agree; a new source edited between them, or a new file of no language that
    /// grew, makes them disagree on that path alone.
    /// </summary>
    [Fact]
    public void ANewFileChangedBetweenTwoDiscoveriesMakesThemDisagree()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("fingerprints");

            repository.Write("src/Kept.cs", Eight);
            repository.Write("src/Edited.cs", Eight);
            repository.Write("data.txt", "data\n");

            var first = Read(sandbox, repository);
            var again = Read(sandbox, repository);

            repository.Write("src/Edited.cs", Eight.Replace("two", "owt", StringComparison.Ordinal));
            File.AppendAllText(Path.Combine(repository.Folder, "data.txt"), "more\n");
            var changed = Read(sandbox, repository);

            Assert.True(first.IsConsistentWith(again));
            Assert.False(first.IsConsistentWith(changed));
            Assert.Equal(new string[] { "data.txt", "src/Edited.cs" }, first.PathsThatDifferFrom(changed));
        }
    }

    /// <summary>
    /// Tracked files of a folder left out, behind a filter that always fails, stop nothing and are named to git in no
    /// command, while the files beside them keep the lines, statuses and fingerprints they have without that folder: an edit
    /// under a name with a pathspec's brackets, a source marked as having no text patch, a deletion and an intended addition.
    /// </summary>
    [Fact]
    public void TrackedFilesLeftOutNeverReachGitsPatchBesideOtherChanges()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("left-out-mixed");

            repository.Write(".gitattributes", Text("src/Marked.cs -diff", "src/Gen/*.cs -diff filter=broken"));
            repository.Write("src/a[b].cs", Eight);
            repository.Write("src/Marked.cs", Eight);
            repository.Write("src/Gone.cs", Eight);
            repository.Write("src/Gen/Edited.cs", Eight);
            repository.Write("src/Gen/Gone.cs", Eight);
            repository.Commit("initial");
            repository.Write("src/a[b].cs", Eight.Replace("two", "TWO", StringComparison.Ordinal));
            repository.Write("src/Marked.cs", Eight.Replace("five", "FIVE", StringComparison.Ordinal));
            repository.Write("src/Intent.cs", Eight);
            repository.Git("add", "-N", "src/Intent.cs");
            File.Delete(Path.Combine(repository.Folder, "src", "Gone.cs"));
            var alone = Read(sandbox, repository);

            repository.Write("src/Gen/Edited.cs", Eight.Replace("one", "ONE", StringComparison.Ordinal));
            File.Delete(Path.Combine(repository.Folder, "src", "Gen", "Gone.cs"));
            repository.Git("config", "filter.broken.clean", "exit 1");
            repository.Git("config", "filter.broken.required", "true");
            var unfiltered = sandbox.RunGit(repository.Folder, "diff-files", "-p");
            var runner = new RecordingRunner(sandbox.Runner);

            var list = ReadWithoutGenerated(runner, repository);

            Assert.NotEqual(0, unfiltered.ExitCode);
            Assert.True(list.Succeeded, list.Failure);
            Assert.Equal(new string[] { "src/Gone.cs Deleted none", "src/Intent.cs Added whole", "src/Marked.cs Modified 5-5", "src/a[b].cs Modified 2-2" }, Describe(list));
            Assert.True(alone.IsConsistentWith(list));
            Assert.Empty(list.Notes);
            Assert.Equal(new string[] { "src/Gen/Edited.cs", "src/Gen/Gone.cs" }, _leftOut);
            Assert.DoesNotContain("src/Gen/", string.Join('\n', CommandsOf(runner)), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A filter that fails on a file left out while git lists the changes stops nothing, though git runs it on a file of the
    /// same size and time as its entry in the index. Such a file that did not change is not counted as left out, and still
    /// reaches no patch when nothing else is left out. A filter that fails so on a file that is kept ends the discovery, also
    /// when that file did not change.
    /// </summary>
    [Fact]
    public void AFilterThatFailsWhileGitListsStopsTheDiscoveryOnlyOnAFileThatIsKept()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("left-out-listing");

            // later than the index, so that only the contents tell such a file apart, on every system
            var later = new DateTime(2035, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var generated = Path.Combine(repository.Folder, "src", "Gen", "Edited.cs");
            var runner = new RecordingRunner(sandbox.Runner);

            repository.Git("config", "core.trustctime", "false");
            repository.Write(".gitattributes", Text("src/Gen/*.cs filter=broken", "src/Same.cs filter=kept"));
            repository.Write("src/Gen/Edited.cs", Eight);
            repository.Write("src/Gen/Same.cs", Eight);
            repository.Write("src/Same.cs", Eight);
            repository.Write("src/Plain.cs", Eight);
            File.SetLastWriteTimeUtc(generated, later);
            File.SetLastWriteTimeUtc(Path.Combine(repository.Folder, "src", "Gen", "Same.cs"), later);
            File.SetLastWriteTimeUtc(Path.Combine(repository.Folder, "src", "Same.cs"), later);
            repository.Commit("initial");
            repository.Write("src/Gen/Edited.cs", Eight.Replace("one", "ONE", StringComparison.Ordinal));
            File.SetLastWriteTimeUtc(generated, later);
            repository.Write("src/Plain.cs", Eight.Replace("two", "2", StringComparison.Ordinal));
            repository.Git("config", "filter.broken.clean", "exit 1");
            repository.Git("config", "filter.broken.required", "true");
            repository.Git("config", "filter.kept.clean", "cat");
            repository.Git("config", "filter.kept.required", "true");
            var plainListing = sandbox.RunGit(repository.Folder, "diff-files", "--raw");
            var before = InventoryOf(Path.Combine(repository.Folder, ".git"));

            var list = ReadWithoutGenerated(sandbox.Runner, repository);

            Assert.NotEqual(0, plainListing.ExitCode);
            Assert.True(list.Succeeded, list.Failure);
            Assert.Equal(new string[] { "src/Plain.cs Modified 2-2" }, Describe(list));
            Assert.Equal(new string[] { "src/Gen/Edited.cs" }, _leftOut);
            Assert.Equal(before, InventoryOf(Path.Combine(repository.Folder, ".git")));

            // now no file left out changed, and their filter still keeps git from listing
            repository.Write("src/Gen/Edited.cs", Eight);
            File.SetLastWriteTimeUtc(generated, later);
            _leftOut.Clear();

            var unchanged = ReadWithoutGenerated(runner, repository);

            Assert.True(unchanged.Succeeded, unchanged.Failure);
            Assert.Equal(new string[] { "src/Plain.cs Modified 2-2" }, Describe(unchanged));
            Assert.Empty(_leftOut);
            Assert.DoesNotContain("src/Gen/", string.Join('\n', CommandsOf(runner)), StringComparison.Ordinal);

            repository.Git("config", "filter.kept.clean", "exit 1");

            Assert.Contains("src/Same.cs", GitFailureWithoutGenerated(sandbox.Runner, repository), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// When every tracked change is left out git is asked for no patch, and a changed link and a changed binary file there get
    /// no note, as they do when nothing is left out. A submodule that moved there is no file, so it is not left out as one.
    /// </summary>
    [Fact]
    public void OnlyFilesLeftOutAskForNoPatchAndGiveNoNote()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("left-out-only");
            var submodule = Path.Combine(repository.Folder, "src", "Gen", "lib");

            // links as plain files that hold their target, so that every machine can change one
            repository.Git("config", "core.symlinks", "false");
            repository.Write("src/Gen/Image.png", "a\0b");
            repository.Write("src/Gen/Pointer.cs", "First.cs");
            repository.Git("add", "src/Gen/Image.png");
            repository.Git("update-index", "--add", "--cacheinfo", "120000," + repository.Git("hash-object", "-w", "src/Gen/Pointer.cs") + ",src/Gen/Pointer.cs");
            Directory.CreateDirectory(submodule);
            sandbox.Git(submodule, "init");
            sandbox.Git(submodule, "commit", "-q", "--allow-empty", "-m", "inner");
            repository.Git("update-index", "--add", "--cacheinfo", "160000," + sandbox.Git(submodule, "rev-parse", "HEAD") + ",src/Gen/lib");
            repository.Git("commit", "-q", "-m", "initial");
            sandbox.Git(submodule, "commit", "-q", "--allow-empty", "-m", "moved");
            repository.Write("src/Gen/Image.png", "a\0changed");
            repository.Write("src/Gen/Pointer.cs", "Second.cs");
            var runner = new RecordingRunner(sandbox.Runner);

            var noted = Read(sandbox, repository);
            var list = ReadWithoutGenerated(runner, repository);

            Assert.Equal(new string[] { "1 changed binary file of no known language was not looked at.", "1 changed link was not followed." }, noted.Notes);
            Assert.True(list.IsEmpty, list.Failure);
            Assert.Empty(list.Notes);
            Assert.Equal(new string[] { "src/Gen/Image.png", "src/Gen/Pointer.cs" }, _leftOut);
            Assert.Empty(PatchCommandsOf(runner));
        }
    }

    /// <summary>
    /// A caller that leaves a folder out costs one patch of everything while nothing there changed; once something did, the
    /// other files are asked for by name, many to a command.
    /// </summary>
    [Fact]
    public void ManyFilesBesideOneLeftOutAreAskedForInFewCommands()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("left-out-many");
            var expected = new List<string>();

            for(var i = 0; i < 60; i++)
            {
                repository.Write($"src/File{i:00}.cs", Eight);
                expected.Add($"src/File{i:00}.cs Modified 4-4");
            }

            repository.Write("src/Gen/Made.cs", Eight);
            repository.Commit("initial");

            for(var i = 0; i < 60; i++)
            {
                repository.Write($"src/File{i:00}.cs", Eight.Replace("four", "FOUR", StringComparison.Ordinal));
            }

            var whole = new RecordingRunner(sandbox.Runner);
            var byName = new RecordingRunner(sandbox.Runner);

            var before = ReadWithoutGenerated(whole, repository);

            repository.Write("src/Gen/Made.cs", Eight.Replace("one", "ONE", StringComparison.Ordinal));
            var after = ReadWithoutGenerated(byName, repository);

            Assert.Equal(expected, Describe(before));
            Assert.DoesNotContain("--", Assert.Single(PatchCommandsOf(whole)));
            Assert.Equal(expected, Describe(after));
            Assert.Equal(2, PatchCommandsOf(byName).Count);
            Assert.True(before.IsConsistentWith(after));
        }
    }

    /// <summary>
    /// An unresolved conflict in a folder left out still ends the discovery with its path, and an index that changes while
    /// only files left out changed still fails it.
    /// </summary>
    [Fact]
    public void AConflictOrAnIndexChangeStopsTheDiscoveryInAFolderLeftOutToo()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("left-out-errors");
            var runner = new RecordingRunner(sandbox.Runner);

            repository.Write("src/Gen/Clash.cs", Eight);
            repository.Commit("initial");
            repository.Write("src/Gen/Clash.cs", Eight.Replace("two", "TWO", StringComparison.Ordinal));
            runner.StageAfter("--raw", repository, "src/Gen/Later.cs");

            var raced = ReadWithoutGenerated(runner, repository);

            repository.Commit("main");
            repository.Git("checkout", "-q", "-b", "other", "HEAD~1");
            repository.Write("src/Gen/Clash.cs", Eight.Replace("two", "OTHER", StringComparison.Ordinal));
            repository.Commit("other");
            var merge = sandbox.RunGit(repository.Folder, "merge", "-q", "main");
            var clashed = ReadWithoutGenerated(sandbox.Runner, repository);

            Assert.True(runner.Staged);
            Assert.False(raced.Succeeded);
            Assert.Contains("index changed", raced.Failure, StringComparison.Ordinal);
            Assert.NotEqual(0, merge.ExitCode);
            Assert.False(clashed.Succeeded);
            Assert.Equal(new string[] { "src/Gen/Clash.cs" }, clashed.UnmergedPaths);
        }
    }

    /// <summary>
    /// Runs git through the sandbox and records each command's arguments and the index it named; it can stage a new file
    /// once, right after the first command that has a given argument, to change the index in the middle of a discovery.
    /// </summary>
    private sealed class RecordingRunner : IProcessRunner
    {
        private readonly IProcessRunner _inner;
        private string _trigger;
        private SandboxRepository _repository;
        private string _path;

        public RecordingRunner(IProcessRunner inner)
        {
            _inner = inner;
        }

        public List<List<string>> Commands { get; } = new List<List<string>>();

        public List<string> IndexFiles { get; } = new List<string>();

        public bool Staged { get; private set; }

        public void StageAfter(string trigger, SandboxRepository repository, string path)
        {
            _trigger = trigger;
            _repository = repository;
            _path = path;
        }

        public ProcessResult Run(ProcessRequest request)
        {
            var result = _inner.Run(request);
            var arguments = new List<string>(request.Arguments);

            Commands.Add(arguments);

            if(request.Environment != null && request.Environment.TryGetValue("GIT_INDEX_FILE", out var index))
                IndexFiles.Add(index);

            if(_trigger != null && !Staged && arguments.Contains(_trigger))
            {
                Staged = true;
                _repository.Write(_path, Eight);
                _repository.Git("add", _path);
            }

            return result;
        }
    }
}