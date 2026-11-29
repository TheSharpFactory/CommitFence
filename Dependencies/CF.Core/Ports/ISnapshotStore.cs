using System.Collections.Generic;

namespace CF.Core.Ports;

/// <summary>
/// The private copy of a repository's files, kept in the product's own data folder.
/// It is never the developer's working folder.
/// </summary>
public interface ISnapshotStore
{
    /// <summary>
    /// Moves the private copy to the tree and returns its folder. Only what differs from the tree it held before is
    /// changed. Throws <see cref="GitException" /> when it cannot be done.
    /// </summary>
    /// <param name="repository">The repository whose private checkout is updated.</param>
    /// <param name="tree">The git tree object id or revision to check out.</param>
    /// <returns>The working folder path of the private checkout.</returns>
    string MoveTo(RepositoryLocation repository, string tree);

    /// <summary>Lists the tracked changes in the private copy.</summary>
    /// <param name="repository">The repository whose private checkout is inspected.</param>
    /// <returns>The repository-relative paths of tracked files with modifications.</returns>
    IReadOnlyList<string> ReadChangedFiles(RepositoryLocation repository);

    /// <summary>Builds a unified diff from two texts without using the repository's index or filters.</summary>
    /// <param name="repository">The repository context used to invoke git diff.</param>
    /// <param name="file">The display path used in the unified diff header.</param>
    /// <param name="before">The baseline file text.</param>
    /// <param name="after">The updated file text.</param>
    /// <returns>The unified diff text comparing <paramref name="before"/> and <paramref name="after"/>.</returns>
    string MakePatch(RepositoryLocation repository, string file, string before, string after);

    /// <summary>Lists files outside the private copy's index, including build outputs.</summary>
    /// <param name="repository">The repository whose private checkout is inspected.</param>
    /// <returns>The repository-relative paths of untracked files in the private checkout.</returns>
    IReadOnlyList<string> ReadUntrackedFiles(RepositoryLocation repository);
}