using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Git;
using CF.Core.Ports;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The git question "which of these files differ in the working folder from the tree" on real git: a path with a space, a
/// file deleted on disk, a file equal on disk and a file changed on disk, for the staged tree and for a commit's tree.
/// </summary>
public sealed class WorkFolderComparisonTests
{
    private static string SpacedPath { get; } = "a folder/with space.cs";

    private static string ChangedPath { get; } = "src/changed.cs";

    private static string DeletedPath { get; } = "src/deleted.cs";

    private static string EqualPath { get; } = "src/equal.cs";

    private static readonly string[] _askedPaths = new string[] { SpacedPath, ChangedPath, DeletedPath, EqualPath };
    private static readonly string[] _expectedDiffering = new string[] { SpacedPath, ChangedPath, DeletedPath };

    /// <summary>
    /// The files that differ are exactly the changed, the deleted and the one with a space in its path; the file that was
    /// only written again with the same text does not differ. The answer is the same for the staged tree and for a commit's
    /// tree.
    /// </summary>
    /// <param name="origin">Where the tree comes from.</param>
    [Theory]
    [InlineData(TreeOrigin.StagedIndex)]
    [InlineData(TreeOrigin.Commit)]
    public void OnlyTheFilesWithOtherContentOnDiskDiffer(TreeOrigin origin)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = PrepareRepository(sandbox);
            var git = new GitCommandLine(sandbox.Runner);
            var location = git.FindRepository(repository.Folder);
            var stateBefore = repository.CaptureDeveloperState();

            var differing = git.PathsDifferingInWorkFolder(location, TreeOf(git, location, origin), _askedPaths, origin);

            Assert.Equal(_expectedDiffering, SortedOrdinal(differing));
            Assert.Equal(stateBefore, repository.CaptureDeveloperState());
        }
    }

    /// <summary>
    /// A hook runs with the index of the commit being made in its environment. The files of a commit's tree are compared with
    /// the repository's own index, so an index that holds no file there never makes every file differ.
    /// </summary>
    [Fact]
    public void TheIndexTheCallerNamesIsNotWhatACommitsTreeIsComparedWith()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = PrepareRepository(sandbox);
            var plain = new GitCommandLine(sandbox.Runner);
            var location = plain.FindRepository(repository.Folder);
            var tree = TreeOf(plain, location, TreeOrigin.Commit);
            var inHook = new GitCommandLine(new CallerIndexRunner(sandbox.Runner, Path.Combine(sandbox.Root, "no-such-index")));

            var differing = inHook.PathsDifferingInWorkFolder(location, tree, _askedPaths, TreeOrigin.Commit);

            Assert.Equal(_expectedDiffering, SortedOrdinal(differing));
        }
    }

    /// <summary>
    /// Git is not asked at all when there is no file to ask about: a git that would fail is never reached.
    /// </summary>
    [Fact]
    public void NoFilesAreNoQuestion()
    {
        var git = new GitCommandLine(new NoProcessRunner());
        var location = new RepositoryLocation("/work/repo", "/work/repo/.git");

        var differing = git.PathsDifferingInWorkFolder(location, "no-such-tree", Array.Empty<string>(), TreeOrigin.StagedIndex);

        Assert.Empty(differing);
    }

    private static SandboxRepository PrepareRepository(GitSandbox sandbox)
    {
        var repository = sandbox.CreateRepository("comparison");

        repository.Write(SpacedPath, "class Spaced { }\n");
        repository.Write(ChangedPath, "class Changed { }\n");
        repository.Write(DeletedPath, "class Deleted { }\n");
        repository.Write(EqualPath, "class Equal { }\n");
        repository.Commit("base");

        repository.Write(SpacedPath, "class Spaced { int x; }\n");
        repository.Write(ChangedPath, "class Changed { int x; }\n");
        File.Delete(Path.Combine(repository.Folder, DeletedPath));
        repository.Write(EqualPath, "class Equal { }\n");

        return repository;
    }

    private static string TreeOf(GitCommandLine git, RepositoryLocation location, TreeOrigin origin)
    {
        if(origin == TreeOrigin.StagedIndex)
            return git.WriteStagedTree(location);

        return git.ResolveTree(location, "HEAD");
    }

    private static List<string> SortedOrdinal(IReadOnlyList<string> paths)
    {
        var sorted = new List<string>(paths);

        sorted.Sort(string.CompareOrdinal);

        return sorted;
    }
}