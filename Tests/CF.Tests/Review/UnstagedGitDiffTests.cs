using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CF.Adapters.Git;
using CF.Core.Changes;
using CF.Core.Ports;
using CF.Core.Texts;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The tracked half of the discovery of unstaged changes, on real git: the lines of each tracked file that differ from the
/// index, the files left out, and an index that stays byte for byte as it was.
/// </summary>
public sealed class UnstagedGitDiffTests
{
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

    private static UnstagedChangeList Read(GitSandbox sandbox, SandboxRepository repository, string indexFile)
    {
        var location = new RepositoryLocation(repository.Folder, Path.Combine(repository.Folder, ".git"));
        var reader = new UnstagedGitDiff(new GitRunner(sandbox.Runner));

        return reader.Read(location, indexFile, LanguageOf);
    }

    private static string HashOf(string file)
    {
        return Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)));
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

    private static List<string> PathsOf(UnstagedChangeList list)
    {
        var paths = new List<string>();

        foreach(var file in list.Files)
        {
            paths.Add(file.Path);
        }

        return paths;
    }

    /// <summary>
    /// The changed lines as short words: <c>6-6</c>, <c>after 2</c>, <c>whole</c>; separated by a comma.
    /// </summary>
    private static string Describe(IReadOnlyList<LineRange> lines)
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

        return string.Join(",", words);
    }

    /// <summary>
    /// The text with one line, counted from 1, replaced.
    /// </summary>
    private static string WithLine(string text, int line, string replacement)
    {
        var result = new StringBuilder();
        var remaining = text.AsSpan();
        var number = 0;

        while(remaining.Length > 0)
        {
            var current = TextPieces.TakeNext(ref remaining, '\n');

            number++;

            if(number == line)
            {
                result.Append(replacement);
            }
            else
            {
                result.Append(current);
            }

            result.Append('\n');
        }

        return result.ToString();
    }

    /// <summary>
    /// A file with one change staged and another made after it gives only the later one: the unstaged lines, not the staged.
    /// </summary>
    [Fact]
    public void APartlyStagedFileGivesOnlyTheLinesChangedAfterStaging()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("partly-staged");

            repository.Write("src/Billing.cs", Eight);
            repository.Commit("initial");
            repository.Write("src/Billing.cs", WithLine(Eight, 2, "TWO"));
            repository.Git("add", "src/Billing.cs");
            repository.Write("src/Billing.cs", WithLine(WithLine(Eight, 2, "TWO"), 6, "SIX"));
            var indexBefore = HashOf(IndexOf(repository));

            var list = Read(sandbox, repository, IndexOf(repository));

            Assert.True(list.Succeeded, list.Failure);
            Assert.Equal(new string[] { "src/Billing.cs" }, PathsOf(list));
            var file = FileOf(list, "src/Billing.cs");

            Assert.Equal(ChangeStatus.Modified, file.Status);
            Assert.Equal("csharp", file.Language);
            Assert.Equal("6-6", Describe(file.ChangedLines));
            Assert.NotEqual(string.Empty, list.FingerprintOf("src/Billing.cs"));
            Assert.Equal(UnstagedGitDiff.IdentityOfIndex(IndexOf(repository)), list.IndexIdentity);
            Assert.Equal(indexBefore, HashOf(IndexOf(repository)));
        }
    }

    /// <summary>
    /// A file whose stamps changed and whose bytes did not is listed by git as changed, has no patch, and is left out; the
    /// index is not refreshed for it.
    /// </summary>
    [Fact]
    public void AFileWhoseStampsAloneChangedIsLeftOutAndTheIndexIsNotRewritten()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("stamps");
            var path = Path.Combine(repository.Folder, "src", "Same.cs");

            repository.Write("src/Same.cs", Eight);
            repository.Commit("initial");
            File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddHours(1));
            var indexBefore = HashOf(IndexOf(repository));

            Assert.Contains("src/Same.cs", repository.Git("diff-files", "--raw"), StringComparison.Ordinal);

            var list = Read(sandbox, repository, IndexOf(repository));

            Assert.True(list.IsEmpty, list.Failure);
            Assert.Empty(list.Notes);
            Assert.Equal(indexBefore, HashOf(IndexOf(repository)));
        }
    }

    /// <summary>
    /// Lines only removed leave a point after the line they followed, 0 at the top of the file; a deleted file is listed with
    /// no lines.
    /// </summary>
    [Fact]
    public void RemovedLinesGiveRemovalPointsAndADeletedFileHasNoLines()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("removals");

            repository.Write("src/Middle.cs", Eight);
            repository.Write("src/Top.cs", Eight);
            repository.Write("src/Gone.cs", Eight);
            repository.Commit("initial");
            repository.Write("src/Middle.cs", Text("one", "two", "five", "six", "seven", "eight"));
            repository.Write("src/Top.cs", Text("two", "three", "four", "five", "six", "seven", "eight"));
            File.Delete(Path.Combine(repository.Folder, "src", "Gone.cs"));

            var list = Read(sandbox, repository, IndexOf(repository));

            Assert.True(list.Succeeded, list.Failure);
            Assert.Equal(new string[] { "src/Gone.cs", "src/Middle.cs", "src/Top.cs" }, PathsOf(list));
            Assert.Equal("after 2", Describe(FileOf(list, "src/Middle.cs").ChangedLines));
            Assert.Equal("after 0", Describe(FileOf(list, "src/Top.cs").ChangedLines));
            var gone = FileOf(list, "src/Gone.cs");

            Assert.Equal(ChangeStatus.Deleted, gone.Status);
            Assert.Empty(gone.ChangedLines);
        }
    }

    /// <summary>
    /// An intent-to-add entry, before the first commit too and empty too, is one whole addition.
    /// </summary>
    [Fact]
    public void AnIntentToAddEntryIsOneWholeAddition()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("intent");

            repository.Write("src/New.cs", Text("class New", "{", "}"));
            repository.Write("src/Empty.cs", string.Empty);
            repository.Git("add", "-N", "src/New.cs", "src/Empty.cs");
            var indexBefore = HashOf(IndexOf(repository));

            var list = Read(sandbox, repository, IndexOf(repository));

            Assert.True(list.Succeeded, list.Failure);
            Assert.Equal(new string[] { "src/Empty.cs", "src/New.cs" }, PathsOf(list));

            foreach(var file in list.Files)
            {
                Assert.Equal(ChangeStatus.Added, file.Status);
                Assert.Equal("whole", Describe(file.ChangedLines));
            }

            Assert.NotEqual(string.Empty, list.FingerprintOf("src/New.cs"));
            Assert.Equal(indexBefore, HashOf(IndexOf(repository)));
        }
    }

    /// <summary>
    /// A source the attributes mark binary is read as text and gets its real hunk; a binary file no language reads is not
    /// read as text, is left out of the list and is counted in a note.
    /// </summary>
    [Fact]
    public void ASourceMarkedBinaryGetsItsHunksAndARealBinaryIsOnlyCounted()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("binary");
            var image = Path.Combine(repository.Folder, "assets", "logo.png");

            repository.Write(".gitattributes", Text("*.cs binary", "*.png binary"));
            repository.Write("src/Code.cs", Eight);
            repository.Write("assets/logo.png", string.Empty);
            File.WriteAllBytes(image, new byte[] { 0x89, 0x50, 0x00, 0x01, 0x02 });
            repository.Commit("initial");
            repository.Write("src/Code.cs", WithLine(Eight, 3, "THREE"));
            File.WriteAllBytes(image, new byte[] { 0x89, 0x50, 0x00, 0x01, 0x03 });

            var list = Read(sandbox, repository, IndexOf(repository));

            Assert.True(list.Succeeded, list.Failure);
            Assert.Equal(new string[] { "src/Code.cs" }, PathsOf(list));
            Assert.Equal("3-3", Describe(FileOf(list, "src/Code.cs").ChangedLines));
            Assert.Equal(new string[] { "1 changed binary file of no known language was not looked at." }, list.Notes);
        }
    }

    /// <summary>
    /// A change of mode alone has no hunk and is left out; a change of mode with a change of text keeps its hunk.
    /// </summary>
    [Fact]
    public void AChangeOfModeAloneIsLeftOut()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("mode");

            repository.Git("config", "core.filemode", "true");
            repository.Write("tools/run.cs", Eight);
            repository.Write("tools/edit.cs", Eight);
            repository.Commit("initial");
            repository.Git("update-index", "--chmod=+x", "tools/run.cs", "tools/edit.cs");
            repository.Write("tools/edit.cs", WithLine(Eight, 4, "FOUR"));

            Assert.Contains("tools/run.cs", repository.Git("diff-files", "--raw"), StringComparison.Ordinal);

            var list = Read(sandbox, repository, IndexOf(repository));

            Assert.True(list.Succeeded, list.Failure);
            Assert.Equal(new string[] { "tools/edit.cs" }, PathsOf(list));
            Assert.Equal("4-4", Describe(FileOf(list, "tools/edit.cs").ChangedLines));
        }
    }

    /// <summary>
    /// A submodule whose commit moved and whose folder holds new files is not part of the list.
    /// </summary>
    [Fact]
    public void ASubmoduleIsLeftOut()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("outer");
            var inner = Path.Combine(repository.Folder, "lib");

            Directory.CreateDirectory(inner);
            sandbox.Git(inner, "init");
            File.WriteAllText(Path.Combine(inner, "Lib.cs"), Eight);
            sandbox.Git(inner, "add", "Lib.cs");
            sandbox.Git(inner, "commit", "-q", "-m", "inner");
            repository.Write("src/Main.cs", Eight);
            repository.Git("add", "src/Main.cs");
            repository.Git("update-index", "--add", "--cacheinfo", "160000," + sandbox.Git(inner, "rev-parse", "HEAD") + ",lib");
            repository.Git("commit", "-q", "-m", "outer");
            File.WriteAllText(Path.Combine(inner, "Lib.cs"), WithLine(Eight, 1, "ONE"));
            sandbox.Git(inner, "commit", "-q", "-a", "-m", "moved");
            File.WriteAllText(Path.Combine(inner, "Lib.cs"), WithLine(Eight, 2, "TWO"));

            Assert.Contains("lib", repository.Git("diff-files", "--raw"), StringComparison.Ordinal);

            var list = Read(sandbox, repository, IndexOf(repository));

            Assert.True(list.IsEmpty, list.Failure);
        }
    }

    /// <summary>A regular source file in place of a gitlink is a whole addition in the enclosing repository.</summary>
    [Fact]
    public void ASourceFileReplacingASubmoduleIsReviewedInFull()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("outer");

            repository.Git("commit", "-q", "--allow-empty", "-m", "base");
            repository.Git("update-index", "--add", "--cacheinfo", "160000," + repository.Git("rev-parse", "HEAD") + ",Changed.cs");
            repository.Write("Changed.cs", Eight);

            var list = Read(sandbox, repository, IndexOf(repository));

            Assert.True(list.Succeeded, list.Failure);
            var file = Assert.Single(list.Files);

            Assert.Equal("Changed.cs", file.Path);
            Assert.Equal(ChangeStatus.Added, file.Status);
            Assert.Equal("whole", Describe(file.ChangedLines));
        }
    }

    /// <summary>
    /// Paths with a pathspec's brackets, a " b/" inside, and letters outside ASCII are given as they are; the second reading
    /// as text asks git for them literally. Where the file system allows a double quote in a name, a name git quotes is read
    /// too.
    /// </summary>
    [Fact]
    public void LiteralAndUnicodePathsAreReadAsTheyAre()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("paths");
            var paths = new List<string> { "src b/a[b].cs", "src b/ab.cs", "ünïcödé/Fïlé.cs" };

            if(!OperatingSystem.IsWindows())
                paths.Add("src/say \"hi\".cs");

            repository.Write(".gitattributes", Text("*.cs binary"));

            foreach(var path in paths)
            {
                repository.Write(path, Eight);
            }

            repository.Commit("initial");

            for(var i = 0; i < paths.Count; i++)
            {
                repository.Write(paths[i], WithLine(Eight, i + 1, "CHANGED"));
            }

            var list = Read(sandbox, repository, IndexOf(repository));
            var expected = new List<string>(paths);

            expected.Sort(StringComparer.Ordinal);

            Assert.True(list.Succeeded, list.Failure);
            Assert.Equal(expected, PathsOf(list));

            for(var i = 0; i < paths.Count; i++)
            {
                Assert.Equal((i + 1) + "-" + (i + 1), Describe(FileOf(list, paths[i]).ChangedLines));
            }
        }
    }

    /// <summary>
    /// An alternate index is the one compared with: a change staged in it alone is not unstaged there, and is in the
    /// repository's own index. Neither index is rewritten.
    /// </summary>
    [Fact]
    public void AnAlternateIndexIsTheOneComparedWith()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("alternate");
            var alternate = Path.Combine(sandbox.Root, "alternate-index");

            repository.Write("src/Core.cs", Eight);
            repository.Commit("initial");
            File.Copy(IndexOf(repository), alternate);
            repository.Write("src/Core.cs", WithLine(Eight, 5, "FIVE"));
            var staged = sandbox.RunGitWith(repository.Folder, new Dictionary<string, string>(StringComparer.Ordinal) { ["GIT_INDEX_FILE"] = alternate }, "add", "src/Core.cs");

            Assert.True(staged.ExitCode == 0, staged.Error);
            var ownBefore = HashOf(IndexOf(repository));
            var alternateBefore = HashOf(alternate);

            var throughAlternate = Read(sandbox, repository, alternate);
            var throughOwn = Read(sandbox, repository, IndexOf(repository));

            Assert.True(throughAlternate.IsEmpty, throughAlternate.Failure);
            Assert.Equal(new string[] { "src/Core.cs" }, PathsOf(throughOwn));
            Assert.Equal("5-5", Describe(FileOf(throughOwn, "src/Core.cs").ChangedLines));
            Assert.NotEqual(throughOwn.IndexIdentity, throughAlternate.IndexIdentity);
            Assert.Equal(ownBefore, HashOf(IndexOf(repository)));
            Assert.Equal(alternateBefore, HashOf(alternate));
        }
    }

    /// <summary>
    /// An index with an unresolved conflict fails the reading with its path and lists no file, even beside a changed one.
    /// </summary>
    [Fact]
    public void AnUnmergedIndexFailsWithItsPaths()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("unmerged");

            repository.Write("src/Clash.cs", Eight);
            repository.Write("src/Edited.cs", Eight);
            repository.Commit("initial");
            repository.Git("checkout", "-q", "-b", "other");
            repository.Write("src/Clash.cs", WithLine(Eight, 1, "OTHER"));
            repository.Commit("other");
            repository.Git("checkout", "-q", "main");
            repository.Write("src/Clash.cs", WithLine(Eight, 1, "MAIN"));
            repository.Commit("main");
            var merge = sandbox.RunGit(repository.Folder, "merge", "-q", "other");

            Assert.NotEqual(0, merge.ExitCode);
            repository.Write("src/Edited.cs", WithLine(Eight, 7, "SEVEN"));

            var list = Read(sandbox, repository, IndexOf(repository));

            Assert.False(list.Succeeded);
            Assert.Equal(new string[] { "src/Clash.cs" }, list.UnmergedPaths);
            Assert.Empty(list.Files);
        }
    }

    /// <summary>
    /// Two readings of the same change agree; another change on the same line gives the file another fingerprint, so the
    /// readings no longer agree although the changed lines are the same.
    /// </summary>
    [Fact]
    public void AnotherChangeOnTheSameLinesGivesAnotherFingerprint()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("fingerprints");

            repository.Write("src/Core.cs", Eight);
            repository.Commit("initial");
            repository.Write("src/Core.cs", WithLine(Eight, 3, "first"));

            var first = Read(sandbox, repository, IndexOf(repository));
            var again = Read(sandbox, repository, IndexOf(repository));

            repository.Write("src/Core.cs", WithLine(Eight, 3, "other"));
            var changed = Read(sandbox, repository, IndexOf(repository));

            Assert.True(first.IsConsistentWith(again));
            Assert.Equal("3-3", Describe(FileOf(changed, "src/Core.cs").ChangedLines));
            Assert.False(first.IsConsistentWith(changed));
            Assert.Equal(new string[] { "src/Core.cs" }, first.PathsThatDifferFrom(changed));
        }
    }

    /// <summary>
    /// A repository nothing was added to has no index: the reading succeeds empty with the identity of no index.
    /// </summary>
    [Fact]
    public void ARepositoryWithoutAnIndexReadsEmpty()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("unborn");

            repository.Write("src/Untracked.cs", Eight);

            var list = Read(sandbox, repository, IndexOf(repository));

            Assert.False(File.Exists(IndexOf(repository)));
            Assert.True(list.IsEmpty, list.Failure);
            Assert.Equal(UnstagedGitDiff.IdentityOfIndex(IndexOf(repository)), list.IndexIdentity);
            Assert.NotEqual(string.Empty, list.IndexIdentity);
        }
    }
}