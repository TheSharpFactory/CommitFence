using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Git;
using CF.Adapters.Machine;
using CF.Adapters.Storage;
using CF.Core.Ports;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// Checks that private copies record their owning repository and that gone copies are removed safely.
/// </summary>
public sealed class PrivateCopiesTests
{
    private static string UnusedDriveCandidates { get; } = "ZYXWVUTSRQPONMLKJIHGFED";

    /// <summary>
    /// Proves that moving a private copy writes its owner record and removing gone copies deletes it and returns its paths.
    /// </summary>
    [Fact]
    public void RemovesCopyWhenRepositoryIsGone()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("gone-repo");
            var data = new FolderOfTest(sandbox.DataFolder);
            var git = new GitCommandLine(sandbox.Runner, data);
            var store = new GitSnapshotStore(sandbox.Runner, data);
            var copies = new FilePrivateCopies(data);

            repository.Write("Sample.cs", "public class Sample { }\n");
            repository.Commit("initial");

            var location = git.FindRepository(repository.Folder);
            var tree = repository.Git("rev-parse", "HEAD^{tree}");
            var treeFolder = store.MoveTo(location, tree);
            var dataFolder = RepositoryDataFolder.For(data.RootFolder, location);
            var recordPath = Path.Combine(dataFolder, PrivateCopyOwner.FileName);

            Assert.True(File.Exists(recordPath));

            DeleteDirectoryTree(repository.Folder);

            var removed = copies.RemoveGone();

            Assert.False(Directory.Exists(dataFolder));
            Assert.Single(removed);
            Assert.True(removed.TryGetValue(treeFolder, out var removedOwner));
            Assert.Equal(Path.GetFullPath(location.WorkFolder), removedOwner.WorkFolder);
            Assert.Equal(Path.GetFullPath(location.GitDirectory), removedOwner.GitDirectory);
        }
    }

    /// <summary>
    /// Proves that a private copy whose repository still exists is left untouched.
    /// </summary>
    [Fact]
    public void KeepsCopyWhenRepositoryStillExists()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("present-repo");
            var data = new FolderOfTest(sandbox.DataFolder);
            var git = new GitCommandLine(sandbox.Runner, data);
            var store = new GitSnapshotStore(sandbox.Runner, data);
            var copies = new FilePrivateCopies(data);

            repository.Write("Sample.cs", "public class Sample { }\n");
            repository.Commit("initial");

            var location = git.FindRepository(repository.Folder);
            var tree = repository.Git("rev-parse", "HEAD^{tree}");
            var treeFolder = store.MoveTo(location, tree);
            var dataFolder = RepositoryDataFolder.For(data.RootFolder, location);

            var removed = copies.RemoveGone();

            Assert.Empty(removed);
            Assert.True(Directory.Exists(dataFolder));
            Assert.True(File.Exists(Path.Combine(treeFolder, "Sample.cs")));
        }
    }

    /// <summary>
    /// Proves that a folder inside the data folder without an owner record is never removed.
    /// </summary>
    [Fact]
    public void KeepsCopyWithoutRecord()
    {
        using(var sandbox = new GitSandbox())
        {
            var data = new FolderOfTest(sandbox.DataFolder);
            var legacyFolder = Path.Combine(data.RootFolder, "legacy-repo-12345678");
            var marker = Path.Combine(legacyFolder, "tree", "Kept.cs");
            var copies = new FilePrivateCopies(data);

            Directory.CreateDirectory(Path.GetDirectoryName(marker));
            File.WriteAllText(marker, "kept");

            var removed = copies.RemoveGone();

            Assert.Empty(removed);
            Assert.True(Directory.Exists(legacyFolder));
            Assert.Equal("kept", File.ReadAllText(marker));
        }
    }

    /// <summary>
    /// Proves that a gone repository's copy is kept while a review holds its lock and removed once released.
    /// </summary>
    [Fact]
    public void KeepsCopyWhenLockIsHeld()
    {
        using(var sandbox = new GitSandbox())
        {
            var data = new FolderOfTest(sandbox.DataFolder);
            var goneWork = Path.Combine(sandbox.Root, "gone-locked");
            var goneGit = Path.Combine(goneWork, ".git");
            var location = new RepositoryLocation(goneWork, goneGit);
            var dataFolder = RepositoryDataFolder.For(data.RootFolder, location);
            var reviewLock = new FileReviewLock(data);
            var copies = new FilePrivateCopies(data);

            SeedRecordedCopy(dataFolder, location);

            using(reviewLock.Acquire(location))
            {
                var whileHeld = copies.RemoveGone();

                Assert.Empty(whileHeld);
                Assert.True(Directory.Exists(dataFolder));
            }

            var afterRelease = copies.RemoveGone();

            Assert.False(Directory.Exists(dataFolder));
            Assert.Single(afterRelease);
        }
    }

    /// <summary>
    /// Proves that removing a copy deletes a link or junction inside it as a link without touching its target.
    /// </summary>
    [Fact]
    public void RemovesLinkInsideCopyWithoutTouchingTarget()
    {
        using(var sandbox = new GitSandbox())
        {
            var data = new FolderOfTest(sandbox.DataFolder);
            var outsideFolder = Path.Combine(sandbox.Root, "outside-target");
            var outsideFile = Path.Combine(outsideFolder, "important.txt");
            var goneWork = Path.Combine(sandbox.Root, "gone-linked");
            var location = new RepositoryLocation(goneWork, Path.Combine(goneWork, ".git"));
            var dataFolder = RepositoryDataFolder.For(data.RootFolder, location);
            var innerLink = Path.Combine(dataFolder, "tree", "linked-out");
            var copies = new FilePrivateCopies(data);

            Directory.CreateDirectory(outsideFolder);
            File.WriteAllText(outsideFile, "untouched");
            SeedRecordedCopy(dataFolder, location);
            CreateDirectoryLink(innerLink, outsideFolder);

            var removed = copies.RemoveGone();

            Assert.False(Directory.Exists(dataFolder));
            Assert.Single(removed);
            Assert.True(Directory.Exists(outsideFolder));
            Assert.Equal("untouched", File.ReadAllText(outsideFile));
        }
    }

    /// <summary>
    /// Proves that a top-level link or junction inside the data folder is never removed and its target is untouched.
    /// </summary>
    [Fact]
    public void KeepsTopLevelLinkInDataFolderWithoutTouchingTarget()
    {
        using(var sandbox = new GitSandbox())
        {
            var data = new FolderOfTest(sandbox.DataFolder);
            var outsideFolder = Path.Combine(sandbox.Root, "outside-copy");
            var goneWork = Path.Combine(sandbox.Root, "gone-via-top-link");
            var location = new RepositoryLocation(goneWork, Path.Combine(goneWork, ".git"));
            var topLink = Path.Combine(data.RootFolder, "linked-copy-12345678");
            var copies = new FilePrivateCopies(data);

            Directory.CreateDirectory(data.RootFolder);
            SeedRecordedCopy(outsideFolder, location);
            CreateDirectoryLink(topLink, outsideFolder);

            try
            {
                var removed = copies.RemoveGone();

                Assert.Empty(removed);
                Assert.True(Directory.Exists(topLink));
                Assert.True(File.Exists(Path.Combine(outsideFolder, "tree", "file.txt")));
            }
            finally
            {
                if(Directory.Exists(topLink))
                    Directory.Delete(topLink, false);
            }
        }
    }

    /// <summary>
    /// Proves that read-only files inside a gone repository's copy are cleared and removed cleanly.
    /// </summary>
    [Fact]
    public void RemovesCopyContainingReadOnlyFiles()
    {
        using(var sandbox = new GitSandbox())
        {
            var data = new FolderOfTest(sandbox.DataFolder);
            var goneWork = Path.Combine(sandbox.Root, "gone-readonly");
            var location = new RepositoryLocation(goneWork, Path.Combine(goneWork, ".git"));
            var dataFolder = RepositoryDataFolder.For(data.RootFolder, location);
            var readOnlyFile = Path.Combine(dataFolder, "tree", "objects", "pack-001.pack");
            var copies = new FilePrivateCopies(data);

            SeedRecordedCopy(dataFolder, location);
            Directory.CreateDirectory(Path.GetDirectoryName(readOnlyFile));
            File.WriteAllText(readOnlyFile, "pack-bytes");
            File.SetAttributes(readOnlyFile, FileAttributes.ReadOnly);

            var removed = copies.RemoveGone();

            Assert.False(Directory.Exists(dataFolder));
            Assert.Single(removed);
        }
    }

    /// <summary>
    /// Proves that a copy whose recorded git directory is on a root that does not exist is kept.
    /// </summary>
    [Fact]
    public void KeepsCopyWhenPathRootDoesNotExist()
    {
        var missingRoot = FindMissingRoot();

        if(missingRoot == null)
            return;

        using(var sandbox = new GitSandbox())
        {
            var data = new FolderOfTest(sandbox.DataFolder);
            var unmountedWork = Path.Combine(missingRoot, "unmounted-repo");
            var unmountedGit = Path.Combine(unmountedWork, ".git");
            var location = new RepositoryLocation(unmountedWork, unmountedGit);
            var dataFolder = Path.Combine(data.RootFolder, "unmounted-repo-12345678");
            var copies = new FilePrivateCopies(data);

            SeedRecordedCopy(dataFolder, location);

            var removed = copies.RemoveGone();

            Assert.Empty(removed);
            Assert.True(Directory.Exists(dataFolder));
        }
    }

    /// <summary>
    /// Proves that a folder that cannot be removed now is left for next time while other gone copies are still removed.
    /// </summary>
    [Fact]
    public void ContinuesRemovingOtherCopiesWhenOneCannotBeRemoved()
    {
        if(!OperatingSystem.IsWindows())
            return;

        using(var sandbox = new GitSandbox())
        {
            var data = new FolderOfTest(sandbox.DataFolder);
            var blockedWork = Path.Combine(sandbox.Root, "gone-blocked");
            var blockedLocation = new RepositoryLocation(blockedWork, Path.Combine(blockedWork, ".git"));
            var blockedFolder = RepositoryDataFolder.For(data.RootFolder, blockedLocation);
            var busyFile = Path.Combine(blockedFolder, "tree", "busy.bin");
            var removableWork = Path.Combine(sandbox.Root, "gone-removable");
            var removableLocation = new RepositoryLocation(removableWork, Path.Combine(removableWork, ".git"));
            var removableFolder = RepositoryDataFolder.For(data.RootFolder, removableLocation);
            var copies = new FilePrivateCopies(data);

            SeedRecordedCopy(blockedFolder, blockedLocation);
            File.WriteAllText(busyFile, "in-use");
            SeedRecordedCopy(removableFolder, removableLocation);

            using(new FileStream(busyFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var firstPass = copies.RemoveGone();

                Assert.False(Directory.Exists(removableFolder));
                Assert.True(Directory.Exists(blockedFolder));
                Assert.True(File.Exists(Path.Combine(blockedFolder, PrivateCopyOwner.FileName)));
                Assert.Single(firstPass);
                Assert.True(firstPass.ContainsKey(Path.Combine(removableFolder, "tree")));
            }

            var secondPass = copies.RemoveGone();

            Assert.False(Directory.Exists(blockedFolder));
            Assert.Single(secondPass);
            Assert.True(secondPass.ContainsKey(Path.Combine(blockedFolder, "tree")));
        }
    }

    /// <summary>
    /// Proves that moving a private copy still succeeds even if the owner record file cannot be written.
    /// </summary>
    [Fact]
    public void MoveToSucceedsWhenOwnerRecordCannotBeWritten()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("unwritable-record");
            var data = new FolderOfTest(sandbox.DataFolder);
            var git = new GitCommandLine(sandbox.Runner, data);
            var store = new GitSnapshotStore(sandbox.Runner, data);

            repository.Write("Sample.cs", "public class Sample { }\n");
            repository.Commit("initial");

            var location = git.FindRepository(repository.Folder);
            var dataFolder = RepositoryDataFolder.For(data.RootFolder, location);
            var blockingDirectory = Path.Combine(dataFolder, PrivateCopyOwner.FileName);
            var tree = repository.Git("rev-parse", "HEAD^{tree}");

            Directory.CreateDirectory(blockingDirectory);

            var treeFolder = store.MoveTo(location, tree);

            Assert.True(File.Exists(Path.Combine(treeFolder, "Sample.cs")));
            Assert.True(Directory.Exists(blockingDirectory));
        }
    }

    /// <summary>
    /// Proves that a copy with a folder where another file system is mounted is kept, and what is mounted there untouched.
    /// </summary>
    [Fact]
    public void KeepsCopyThatHoldsAMountedFolder()
    {
        using(var sandbox = new GitSandbox())
        {
            var data = new FolderOfTest(sandbox.DataFolder);
            var goneWork = Path.Combine(sandbox.Root, "gone-with-mount");
            var location = new RepositoryLocation(goneWork, Path.Combine(goneWork, ".git"));
            var dataFolder = RepositoryDataFolder.For(data.RootFolder, location);
            var mounted = Path.GetFullPath(Path.Combine(dataFolder, "tree", "mounted"));
            var mountedFile = Path.Combine(mounted, "theirs.txt");
            var mountedFolders = new HashSet<string>(StringComparer.Ordinal) { mounted };
            var copies = new FilePrivateCopies(data, mountedFolders);

            SeedRecordedCopy(dataFolder, location);
            Directory.CreateDirectory(mounted);
            File.WriteAllText(mountedFile, "not the copy's");

            var removed = copies.RemoveGone();

            Assert.Empty(removed);
            Assert.True(File.Exists(mountedFile));
            Assert.True(File.Exists(Path.Combine(dataFolder, PrivateCopyOwner.FileName)));
        }
    }

    /// <summary>
    /// Proves that a repository that cannot be looked at (no permission below one of its folders) is not taken for gone.
    /// Windows lets a user reach a known path below a closed folder, so the test is for the other systems, and not for
    /// root, whom no permission stops.
    /// </summary>
    [Fact]
    public void KeepsCopyWhenTheRepositoryCannotBeLookedAt()
    {
        if(OperatingSystem.IsWindows() || string.Equals(Environment.UserName, "root", StringComparison.Ordinal))
            return;

        using(var sandbox = new GitSandbox())
        {
            var data = new FolderOfTest(sandbox.DataFolder);
            var closed = Path.Combine(sandbox.Root, "closed");
            var work = Path.Combine(closed, "repo");
            var gitDirectory = Path.Combine(work, ".git");
            var location = new RepositoryLocation(work, gitDirectory);
            var dataFolder = RepositoryDataFolder.For(data.RootFolder, location);
            var copies = new FilePrivateCopies(data);

            Directory.CreateDirectory(gitDirectory);
            SeedRecordedCopy(dataFolder, location);
            File.SetUnixFileMode(closed, UnixFileMode.None);

            try
            {
                var removed = copies.RemoveGone();

                Assert.Empty(removed);
                Assert.True(Directory.Exists(dataFolder));
            }
            finally
            {
                File.SetUnixFileMode(closed, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }
    }

    private static void SeedRecordedCopy(string dataFolder, RepositoryLocation location)
    {
        var treeFolder = Path.Combine(dataFolder, "tree");

        Directory.CreateDirectory(treeFolder);
        File.WriteAllText(Path.Combine(treeFolder, "file.txt"), "content");
        PrivateCopyOwner.TryWrite(dataFolder, location);
    }

    private static void CreateDirectoryLink(string linkPath, string targetPath)
    {
        if(OperatingSystem.IsWindows())
        {
            var runner = new ProcessRunner();
            var arguments = new string[] { "/c", "mklink", "/J", linkPath, targetPath };
            var environment = new Dictionary<string, string>(StringComparer.Ordinal);
            var request = new ProcessRequest
            {
                FileName = "cmd.exe",
                Arguments = arguments,
                WorkingFolder = Path.GetDirectoryName(linkPath),
                Environment = environment,
                TimeLimit = TimeSpan.FromSeconds(15)
            };
            var result = runner.Run(request);

            Assert.True(result.ExitCode == 0, "mklink /J failed: " + result.Output + " " + result.Error);
        }
        else
        {
            Directory.CreateSymbolicLink(linkPath, targetPath);
        }
    }

    private static void DeleteDirectoryTree(string path)
    {
        if(!Directory.Exists(path))
            return;

        foreach(var entry in Directory.EnumerateFileSystemEntries(path, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(entry, FileAttributes.Normal);
        }

        Directory.Delete(path, true);
    }

    private static string FindMissingRoot()
    {
        if(!OperatingSystem.IsWindows())
            return null;

        for(var i = 0; i < UnusedDriveCandidates.Length; i++)
        {
            var root = UnusedDriveCandidates[i] + ":\\";

            if(!Directory.Exists(root))
                return root;
        }

        return null;
    }
}