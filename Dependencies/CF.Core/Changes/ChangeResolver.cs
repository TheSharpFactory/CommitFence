using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Ports;

namespace CF.Core.Changes;

/// <summary>
/// Establishes what a scope changes, from git's objects alone. When it cannot, it
/// says why and never guesses. The unstaged changes are in no tree and are never resolved here.
/// </summary>
public sealed class ChangeResolver
{
    private static string UnstagedInNoTree { get; } = "the unstaged changes are in no tree of git: they are reviewed from the working folder, not resolved into change sets";

    private readonly IGit _git;
    private readonly IReadOnlyList<ILanguage> _languages;
    private readonly IFileSystem _fileSystem;

    /// <summary>
    /// Creates the resolver, which takes the folder of a whole review for one that is not a link.
    /// </summary>
    /// <param name="git">Answers the questions about the repository.</param>
    /// <param name="languages">The languages that give each file its identifier.</param>
    public ChangeResolver(IGit git, IReadOnlyList<ILanguage> languages)
        : this(git, languages, null)
    {
    }

    /// <summary>
    /// Creates the resolver.
    /// </summary>
    /// <param name="git">Answers the questions about the repository.</param>
    /// <param name="languages">The languages that give each file its identifier.</param>
    /// <param name="fileSystem">Says whether the folder of a whole review is a symbolic link or a junction, and where it ends.</param>
    public ChangeResolver(IGit git, IReadOnlyList<ILanguage> languages, IFileSystem fileSystem)
    {
        _git = git;
        _languages = languages;
        _fileSystem = fileSystem;
    }

    /// <summary>
    /// One change set for each pushed ref, or one for the staged content or the range. There is always at least one; a
    /// change set that has nothing to review says why.
    /// </summary>
    /// <param name="repository">The repository the scope is in.</param>
    /// <param name="scope">What the review is asked to look at.</param>
    /// <returns>The change sets of the scope, in the order of its refs.</returns>
    /// <exception cref="ScopeException">The scope cannot be established, or it is the unstaged changes, which no tree holds.</exception>
    /// <exception cref="ReviewTargetException">The folder or project file of a whole review cannot be used.</exception>
    public IReadOnlyList<ChangeSet> Resolve(RepositoryLocation repository, ReviewScope scope)
    {
        try
        {
            return ResolveScope(repository, scope);
        }
        catch(GitException exception)
        {
            throw new ScopeException(exception.Message);
        }
    }

    private IReadOnlyList<ChangeSet> ResolveScope(RepositoryLocation repository, ReviewScope scope)
    {
        var builder = new ChangeSetBuilder(_git, repository, _languages);

        switch(scope.Kind)
        {
            case ScopeKind.Push:
                return new PushChangeResolver(_git, repository, scope.RemoteName, builder).Resolve(scope.PushedRefs);
            case ScopeKind.Staged:
                return new List<ChangeSet> { ResolveStaged(repository, builder) };
            case ScopeKind.Range:
                return new List<ChangeSet> { ResolveRange(repository, builder, scope) };
            case ScopeKind.WholeFolder:
                return new List<ChangeSet> { new WholeFolderResolver(_git, repository, builder, _languages).Resolve(scope.TargetPath, _fileSystem) };
            case ScopeKind.Unstaged:
                // a review that sends the unstaged changes here was routed wrongly: it ends incomplete, never as a pass
                throw new ScopeException(UnstagedInNoTree);
            default:
                throw new ArgumentOutOfRangeException(nameof(scope), scope.Kind, "Unknown scope.");
        }
    }

    private ChangeSet ResolveStaged(RepositoryLocation repository, ChangeSetBuilder builder)
    {
        var staged = _git.WriteStagedTree(repository);
        var commit = _git.ResolveCommit(repository, "HEAD");
        var before = commit;

        if(before == null)
            before = _git.EmptyTree(repository);

        // the commit is read once: the tree it is compared with and the commit the result names are the same one
        var changeSet = builder.Build("staged changes", before, staged).WithStagedTree();

        if(commit == null)
            return changeSet.WithCommit(string.Empty);

        return changeSet.WithCommit(commit);
    }

    private ChangeSet ResolveRange(RepositoryLocation repository, ChangeSetBuilder builder, ReviewScope scope)
    {
        var baseCommit = _git.ResolveCommit(repository, scope.BaseRevision);

        if(baseCommit == null)
            throw new ScopeException($"'{scope.BaseRevision}' is not a revision of this repository");

        var headCommit = _git.ResolveCommit(repository, scope.HeadRevision);

        if(headCommit == null)
            throw new ScopeException($"'{scope.HeadRevision}' is not a revision of this repository");

        var tree = _git.ResolveTree(repository, headCommit);

        if(tree == null)
            throw new ScopeException($"'{scope.HeadRevision}' has no tree");

        return builder.Build($"{scope.BaseRevision}..{scope.HeadRevision}", baseCommit, tree).WithCommit(headCommit);
    }
}