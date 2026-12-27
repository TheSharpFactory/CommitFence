using System;
using CF.Core.Changes;

namespace CF.Core.Ports;

/// <summary>
/// Finds what the working folder changed and is not staged, against the repository's active index (an alternate index
/// named by git's environment included), with the lines of each changed file. It only reads: it writes nothing to the
/// index, the refs or the objects, and checks nothing out.
/// </summary>
/// <remarks>
/// <para>Each call is one discovery. The caller compares a discovery taken before it reads the files with one taken after,
/// through <see cref="UnstagedChangeList.IsConsistentWith" />, to know the changed lines still describe what it read.</para>
/// <para>An unmerged index or a listing git could not complete is returned as a failed list, never as a partial one. Git
/// that cannot be run at all may instead throw <see cref="GitException" /> or <see cref="TimeoutException" />; the caller
/// treats both as a failed discovery.</para>
/// <para>The scope follows what git shows: a file marked assume-unchanged or skip-worktree, a nested repository and a
/// submodule are not part of it.</para>
/// </remarks>
public interface IUnstagedChanges
{
    /// <summary>
    /// Discovers the unstaged changes of the repository.
    /// </summary>
    /// <param name="repository">The repository whose working folder is compared with its active index.</param>
    /// <param name="languageOf">Gives the identifier of the language that owns a path, or nothing when no language does. A
    /// path with a language is a text source: it gets its changed lines even when git's attributes mark it binary, and the
    /// identifier is the <see cref="ChangedFile.Language" /> of its entry.</param>
    /// <param name="skipExcluded">Says whether the caller leaves a path out, or null when it leaves none out. It is asked
    /// about each path git lists, tracked or not, as git gives it (a nested repository ends with a slash), before the lines or
    /// the bytes of any file are read: a path left out is in neither the files nor the notes and cannot fail the discovery. Git
    /// also lists a tracked file whose time or mode alone changed, and only reading it would tell, so it is asked about that
    /// one too; it is not asked about a submodule. Unresolved conflicts and a change of the index fail the discovery wherever
    /// they are.</param>
    /// <returns>The changed files with their lines and the identity of the discovery, or a failed list that says why.</returns>
    UnstagedChangeList Read(RepositoryLocation repository, Func<string, string> languageOf, Func<string, bool> skipExcluded = null);
}