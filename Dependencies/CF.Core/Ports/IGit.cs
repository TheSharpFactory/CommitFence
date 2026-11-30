using System.Collections.Generic;

namespace CF.Core.Ports;

/// <summary>
/// What the product asks of git, always about git's own objects and refs, and nothing is written to the developer's
/// repository except objects (the staged tree). One question reads the working folder: which of some files differ there
/// from a tree.
/// </summary>
/// <remarks>
/// Every method throws <see cref="GitException" /> when git cannot be run or fails unexpectedly.
/// </remarks>
public interface IGit
{
    /// <summary>
    /// The repository the folder belongs to, or nothing when it is not inside one.
    /// </summary>
    /// <param name="folder">The path to a folder inside or outside a git repository.</param>
    /// <returns>The repository's working folder and git directory, or <c>null</c> when <paramref name="folder"/> is not inside a git repository.</returns>
    RepositoryLocation FindRepository(string folder);

    /// <summary>
    /// Whether the history is cut short (a shallow clone), so that common ancestors cannot be trusted.
    /// </summary>
    /// <param name="repository">The repository to inspect.</param>
    /// <returns><c>true</c> if the repository is a shallow clone; otherwise, <c>false</c>.</returns>
    bool IsShallow(RepositoryLocation repository);

    /// <summary>
    /// The commit the revision names, a tag being followed to its commit; nothing when it names no commit the
    /// repository has.
    /// </summary>
    /// <param name="repository">The repository to query.</param>
    /// <param name="revision">The branch, tag, ref, or commit id to resolve.</param>
    /// <returns>The resolved commit object id, or <c>null</c> when <paramref name="revision"/> does not name a commit in the repository.</returns>
    string ResolveCommit(RepositoryLocation repository, string revision);

    /// <summary>
    /// The tree the revision names, a commit or tag being followed to its tree; nothing when it names none.
    /// </summary>
    /// <param name="repository">The repository to query.</param>
    /// <param name="revision">The commit, tag, or tree revision to resolve.</param>
    /// <returns>The resolved tree object id, or <c>null</c> when <paramref name="revision"/> does not name a tree in the repository.</returns>
    string ResolveTree(RepositoryLocation repository, string revision);

    /// <summary>
    /// The tree that has no files.
    /// </summary>
    /// <param name="repository">The repository whose object format determines the empty tree id.</param>
    /// <returns>The object id of the empty tree.</returns>
    string EmptyTree(RepositoryLocation repository);

    /// <summary>
    /// The commits the repository has recorded for the branches of this remote, as of the last time it talked to it.
    /// </summary>
    /// <param name="repository">The repository to query.</param>
    /// <param name="remoteName">The name of the remote whose tracking refs under <c>refs/remotes/</c> are read.</param>
    /// <returns>The commit object ids of the remote-tracking branches for <paramref name="remoteName"/> in git's ref order; empty when none exist.</returns>
    IReadOnlyList<string> RemoteTrackingTips(RepositoryLocation repository, string remoteName);

    /// <summary>
    /// The best common ancestor of all the given commits, or nothing when they have none.
    /// </summary>
    /// <param name="repository">The repository containing the commits.</param>
    /// <param name="commits">One or more commit ids or revisions to find the merge base of.</param>
    /// <returns>The commit object id of the common ancestor (or the single commit itself when <paramref name="commits"/> has one item), or <c>null</c> when none exists.</returns>
    string CommonAncestor(RepositoryLocation repository, IReadOnlyList<string> commits);

    /// <summary>
    /// Whether the tip reaches a commit that none of the excluded commits reach.
    /// </summary>
    /// <param name="repository">The repository to query.</param>
    /// <param name="tip">The commit or revision whose reachable history is tested.</param>
    /// <param name="excluded">The commits or revisions whose reachable history is excluded; may be empty.</param>
    /// <returns><c>true</c> if <paramref name="tip"/> reaches a commit outside <paramref name="excluded"/>; otherwise, <c>false</c>.</returns>
    bool HasCommitsOutside(RepositoryLocation repository, string tip, IReadOnlyList<string> excluded);

    /// <summary>
    /// Whether any local branch or tag holds a commit that the branches recorded for this remote do not hold.
    /// </summary>
    /// <param name="repository">The repository to query.</param>
    /// <param name="remoteName">The name of the remote whose tracking refs represent published history.</param>
    /// <returns><c>true</c> if any local branch or tag holds a commit not reachable from <paramref name="remoteName"/>; otherwise, <c>false</c>.</returns>
    bool HasUnpublishedLocalCommits(RepositoryLocation repository, string remoteName);

    /// <summary>
    /// The tree of what is staged in the index. Throws when the index holds an unfinished merge.
    /// </summary>
    /// <param name="repository">The repository whose staged index is written as a tree object.</param>
    /// <returns>The tree object id of the staged index.</returns>
    string WriteStagedTree(RepositoryLocation repository);

    /// <summary>
    /// The text of the file at this path, written with forward slashes, in the tree; nothing when the tree has no such
    /// file.
    /// </summary>
    /// <param name="repository">The repository holding the tree.</param>
    /// <param name="tree">The tree object id or revision to read from.</param>
    /// <param name="path">The repository-relative file path using forward slashes.</param>
    /// <returns>The blob contents as text, or <c>null</c> when <paramref name="tree"/> has no file at <paramref name="path"/>.</returns>
    string ReadFile(RepositoryLocation repository, string tree, string path);

    /// <summary>
    /// Which of these files hold something else in the working folder than they hold in the tree: a file that is missing
    /// there, or has other content once git has applied the repository's line-ending settings. Nothing is written to the
    /// repository, its index included. Git is asked once for every fifty files, and not at all for an empty list.
    /// </summary>
    /// <param name="repository">The repository holding the tree and the working folder.</param>
    /// <param name="tree">The tree object id to compare the working folder with.</param>
    /// <param name="paths">The repository-relative file paths using forward slashes; git is given them literally.</param>
    /// <param name="origin">Where the tree comes from, which decides the index git reads: the caller's for a staged tree, the repository's own for a commit's.</param>
    /// <returns>The paths among <paramref name="paths"/> that differ, as git writes them, in git's order.</returns>
    IReadOnlyList<string> PathsDifferingInWorkFolder(RepositoryLocation repository, string tree, IReadOnlyList<string> paths, TreeOrigin origin);

    /// <summary>
    /// The unified diff, with no context lines and with renames detected, from one tree or commit to another.
    /// </summary>
    /// <param name="repository">The repository holding both trees or commits.</param>
    /// <param name="before">The baseline tree or commit id.</param>
    /// <param name="after">The target tree or commit id.</param>
    /// <returns>The unified diff text with zero context lines, or an empty string when nothing changed.</returns>
    string ReadDiff(RepositoryLocation repository, string before, string after);

    /// <summary>
    /// The diff of exactly these files, read as text even when git would take a file for binary. Each file is given by
    /// its names (the name it has, and the name it left when it was renamed), written with forward slashes, relative to
    /// the top of the repository; git is given them literally. There may be any number of files.
    /// </summary>
    /// <param name="repository">The repository holding both trees or commits.</param>
    /// <param name="before">The baseline tree or commit id.</param>
    /// <param name="after">The target tree or commit id.</param>
    /// <param name="namesOfEachFile">For each file, the repository-relative path(s) (current name, and prior name if renamed) using forward slashes.</param>
    /// <returns>The unified diff text for the specified files, forced as text.</returns>
    string ReadDiffAsText(RepositoryLocation repository, string before, string after, IReadOnlyList<IReadOnlyList<string>> namesOfEachFile);

    /// <summary>
    /// The paths of the files (not links to other repositories) the tree holds under the folder, in git's order and
    /// written with forward slashes. The folder is relative to the top of the repository and given to git literally;
    /// empty means the whole tree.
    /// </summary>
    /// <param name="repository">The repository holding the tree.</param>
    /// <param name="tree">The tree object id or revision to list.</param>
    /// <param name="folder">The repository-relative folder path using forward slashes, or an empty string for the whole tree.</param>
    /// <returns>The repository-relative paths of all blob entries under <paramref name="folder"/>, using forward slashes and in git's listing order.</returns>
    IReadOnlyList<string> ListFiles(RepositoryLocation repository, string tree, string folder);

    /// <summary>
    /// The name of the branch the working folder is on, or the short id of the commit when HEAD is detached; nothing when
    /// the repository cannot say.
    /// </summary>
    /// <param name="repository">The repository to inspect.</param>
    /// <returns>The checked-out branch name, the short commit id when HEAD is detached, or <c>null</c> when HEAD cannot be resolved.</returns>
    string CurrentBranch(RepositoryLocation repository);

    /// <summary>
    /// Whether the working folder holds anything not committed under the folder (changed, staged or untracked; empty
    /// means the whole repository). It reads the status without taking a lock or touching the index.
    /// </summary>
    /// <param name="repository">The repository to inspect.</param>
    /// <param name="folder">The repository-relative folder path to check, or an empty string for the whole repository.</param>
    /// <returns><c>true</c> if any file under <paramref name="folder"/> is modified, staged, or untracked; otherwise, <c>false</c>.</returns>
    bool HasUncommittedWork(RepositoryLocation repository, string folder);

    /// <summary>
    /// The branch that is checked out, or <c>null</c> when HEAD is detached or the repository has no branch.
    /// </summary>
    /// <param name="repository">The repository to inspect.</param>
    /// <returns>The short name of the checked-out branch, or <c>null</c> when HEAD is detached or unborn.</returns>
    string CheckedOutBranch(RepositoryLocation repository);

    /// <summary>
    /// The names of the repository's remotes, in the order git lists them.
    /// </summary>
    /// <param name="repository">The repository to inspect.</param>
    /// <returns>The configured remote names in the order git lists them.</returns>
    IReadOnlyList<string> RemoteNames(RepositoryLocation repository);

    /// <summary>
    /// The address a push to the remote goes to, or <c>null</c> when the remote has none.
    /// </summary>
    /// <param name="repository">The repository to inspect.</param>
    /// <param name="remoteName">The name of the remote.</param>
    /// <returns>The push URL configured for <paramref name="remoteName"/>, or <c>null</c> when none is configured.</returns>
    string RemoteUrl(RepositoryLocation repository, string remoteName);

    /// <summary>
    /// The remote branch the local branch follows, or <c>null</c> when it follows none.
    /// </summary>
    /// <param name="repository">The repository to inspect.</param>
    /// <param name="branch">The local branch name.</param>
    /// <returns>The configured upstream remote and merge ref for <paramref name="branch"/>, or <c>null</c> when none is configured.</returns>
    BranchUpstream Upstream(RepositoryLocation repository, string branch);

    /// <summary>The remote configured for pushing this branch, before Git's fallback to a default remote.</summary>
    /// <param name="repository">The repository to inspect.</param>
    /// <param name="branch">The local branch name.</param>
    /// <returns>The configured push remote name for <paramref name="branch"/>, or <c>null</c> when none is configured.</returns>
    string ConfiguredPushRemote(RepositoryLocation repository, string branch);

    /// <summary>The value of git's <c>push.default</c> setting, or <c>null</c> when it is not set.</summary>
    /// <param name="repository">The repository to inspect.</param>
    /// <returns>The configured <c>push.default</c> value, or <c>null</c> when it is not set.</returns>
    string PushDefault(RepositoryLocation repository);
}