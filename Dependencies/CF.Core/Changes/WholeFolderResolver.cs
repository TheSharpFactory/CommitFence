using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CF.Core.Code;
using CF.Core.Ports;

namespace CF.Core.Changes;

/// <summary>
/// Turns the target of a whole review into one change set: the last commit's files under the target, read against
/// nothing.
/// </summary>
/// <remarks>
/// The target is a folder, the folder of a project file, or nothing for the whole repository. A project is judged by
/// its folder only: a project that compiles files from outside its own folder is judged for the files inside it, and
/// a second project in the same folder is judged too. The content is the last commit, never the working folder. A
/// target written in other letters than the tracked folder is taken for it when exactly one tracked folder or project
/// file differs from it in case alone.
/// </remarks>
internal sealed class WholeFolderResolver
{
    private readonly IGit _git;
    private readonly RepositoryLocation _repository;
    private readonly ChangeSetBuilder _builder;
    private readonly IReadOnlyList<ILanguage> _languages;

    public WholeFolderResolver(IGit git, RepositoryLocation repository, ChangeSetBuilder builder, IReadOnlyList<ILanguage> languages)
    {
        _languages = languages;
        _git = git;
        _repository = repository;
        _builder = builder;
    }

    /// <exception cref="ScopeException">The repository has no commit.</exception>
    /// <exception cref="ReviewTargetException">The target cannot be used.</exception>
    public ChangeSet Resolve(string targetPath)
    {
        var relative = targetPath.Length == 0 ? string.Empty : RelativeToRepository(targetPath);
        var commit = _git.ResolveCommit(_repository, "HEAD");

        if(commit == null)
            throw new ScopeException("this repository has no commit yet, so there is nothing to review");

        var tree = _git.ResolveTree(_repository, commit);

        if(tree == null)
            throw new ScopeException("the last commit has no tree");

        var target = FindTarget(relative, tree);
        var label = "the whole of " + (target.Folder.Length == 0 ? "the repository" : target.Folder);
        var request = new WholeChangeSetRequest
        {
            Label = label,
            Commit = commit,
            Tree = tree,
            Folder = target.Folder,
            Paths = target.Paths
        };
        var changeSet = _builder.BuildWhole(request);

        return NoteUncommittedWork(changeSet, target.Folder).WithCommit(commit);
    }

    /// <summary>
    /// The target as typed, or, when the commit holds nothing under it, the one tracked spelling that differs in letter
    /// case only.
    /// </summary>
    private WholeFolderTarget FindTarget(string relative, string tree)
    {
        var folder = FolderOf(relative, tree);
        var paths = _git.ListFiles(_repository, tree, folder);

        if(folder.Length == 0 || paths.Count > 0)
            return new WholeFolderTarget(folder, paths);

        var tracked = FolderOf(ChooseTrackedSpelling(relative, tree), tree);

        return new WholeFolderTarget(tracked, _git.ListFiles(_repository, tree, tracked));
    }

    private ChangeSet NoteUncommittedWork(ChangeSet changeSet, string folder)
    {
        return _git.HasUncommittedWork(_repository, folder)
            ? changeSet.WithUncommittedWork("The working folder holds changes that are not committed; they are not part of this review.")
            : changeSet;
    }

    /// <summary>
    /// The folder to review: the target itself, or the folder of the project file it names.
    /// </summary>
    private string FolderOf(string relative, string tree)
    {
        if(relative.Length == 0 || _git.ReadFile(_repository, tree, relative) == null)
            return relative;

        if(!IsProjectFile(relative))
            throw new ReviewTargetException($"'{relative}' is a file but not a project file; name a folder or a project file");

        var bar = relative.LastIndexOf('/');

        if(bar < 0)
            return string.Empty;

        return relative.AsSpan(0, bar).ToString();
    }

    private bool IsProjectFile(string path)
    {
        foreach(var language in _languages)
        {
            if(language.Toolchain != null && language.Toolchain.IsProjectFile(path))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The one tracked folder or file that has the target's path apart from case. With none the target has no files;
    /// with several the person is asked to name one exactly.
    /// </summary>
    private string ChooseTrackedSpelling(string relative, string tree)
    {
        var spellings = new List<string>();

        foreach(var path in _git.ListFiles(_repository, tree, string.Empty))
        {
            if(!IsAtOrUnder(path, relative))
                continue;

            var spelling = path.AsSpan(0, relative.Length).ToString();

            if(!spellings.Contains(spelling))
                spellings.Add(spelling);
        }

        if(spellings.Count == 0)
            throw new ReviewTargetException($"'{relative}' has no files in the last commit (no tracked folder has this name in another letter case either), so there is nothing to review there");

        if(spellings.Count > 1)
            throw new ReviewTargetException($"'{relative}' matches several tracked paths apart from case: {string.Join(", ", QuotedInOrder(spellings))}; name one of them exactly");

        return spellings[0];
    }

    private static List<string> QuotedInOrder(List<string> spellings)
    {
        var quoted = new List<string>();

        foreach(var spelling in spellings.Order(StringComparer.Ordinal))
        {
            quoted.Add($"'{spelling}'");
        }

        return quoted;
    }

    /// <summary>
    /// Whether the tracked path is the target or lies under it, letter case aside.
    /// </summary>
    private static bool IsAtOrUnder(string path, string relative)
    {
        if(!path.StartsWith(relative, StringComparison.OrdinalIgnoreCase))
            return false;

        return path.Length == relative.Length || path[relative.Length] == '/';
    }

    private string RelativeToRepository(string targetPath)
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(_repository.WorkFolder), Path.GetFullPath(targetPath));
        var outside = relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) || Path.IsPathRooted(relative);

        if(outside)
            throw new ReviewTargetException($"'{targetPath}' is outside the repository at {_repository.WorkFolder}");

        return relative == "." ? string.Empty : relative.Replace(Path.DirectorySeparatorChar, '/').Trim('/');
    }
}