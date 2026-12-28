using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CF.Core.Code;
using CF.Core.Ports;

namespace CF.Core.Changes;

/// <summary>
/// Turns the target of a whole review into one change set: the files the last commit lists under the target, read against
/// nothing.
/// </summary>
/// <remarks>
/// The target is a folder, the folder of a project file, or nothing for the whole repository. A project is judged by
/// its folder only: a project that compiles files from outside its own folder is judged for the files inside it, and
/// a second project in the same folder is judged too. Git says which files there are; their content is what the working
/// folder holds, which the review reads where it lies. A target written in other letters than the tracked folder is taken
/// for it when exactly one tracked folder or project file differs from it in case alone. A target that is a link, or lies
/// behind one, is the folder the link ends at when that is inside the working folder, and is refused when it is not; the
/// change set then keeps the path it was named by, so that the review can tell a folder left out by that path.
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

    /// <summary>
    /// The change set of the target, its folder found through the links on the way.
    /// </summary>
    /// <param name="targetPath">The folder or project file to review, as a full path; empty for the whole repository.</param>
    /// <param name="fileSystem">Says whether the target is a link and where it ends.</param>
    /// <exception cref="ScopeException">The repository has no commit.</exception>
    /// <exception cref="ReviewTargetException">The target cannot be used.</exception>
    public ChangeSet Resolve(string targetPath, IFileSystem fileSystem)
    {
        var relative = targetPath.Length == 0 ? string.Empty : RelativeToRepository(targetPath, fileSystem);
        var commit = _git.ResolveCommit(_repository, "HEAD");

        if(commit == null)
            throw new ScopeException("this repository has no commit yet, so there is nothing to review");

        var tree = _git.ResolveTree(_repository, commit);

        if(tree == null)
            throw new ScopeException("the last commit has no tree");

        var target = FindTarget(relative, tree);
        var label = "the whole of " + (target.Folder.Length == 0 ? "the repository" : target.Folder) + ", as it is in the working folder";
        var request = new WholeChangeSetRequest
        {
            Label = label,
            Tree = tree,
            Folder = target.Folder,
            Paths = target.Paths
        };
        var changeSet = _builder.BuildWhole(request).WithCommit(commit);

        return PassesThroughALink(targetPath, relative) ? changeSet.WithLinkedTarget(targetPath) : changeSet;
    }

    // git names a current folder that is a link by its target, so the path as it was named is compared, not the one git gives
    private bool PassesThroughALink(string targetPath, string relative)
    {
        if(targetPath.Length == 0)
            return false;

        var end = Path.GetFullPath(relative, _repository.WorkFolder);

        return !string.Equals(Path.TrimEndingDirectorySeparator(end), Path.TrimEndingDirectorySeparator(targetPath), StringComparison.Ordinal);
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

    /// <summary>
    /// The path git knows the target by, also when the folder it was named from was reached through a link; for a target
    /// that is a link, or lies behind one, the path where the link ends.
    /// </summary>
    private string RelativeToRepository(string targetPath, IFileSystem fileSystem)
    {
        var relative = _repository.PathOf(targetPath);
        var outside = relative == ".." || relative.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(relative);

        if(outside)
            throw new ReviewTargetException($"'{targetPath}' is outside the repository at {_repository.WorkFolder}");

        if(relative.Length == 0)
            return relative;

        var answer = fileSystem.FollowLinks(_repository.WorkFolder, new List<string> { relative })[0];

        if(answer.ReadError != null)
            throw new ReviewTargetException($"'{relative}' cannot be read: {answer.ReadError}");

        if(answer.Kind == LinkKind.Outside)
            throw new ReviewTargetException($"'{relative}' leads outside the repository at {_repository.WorkFolder}");

        if(answer.Kind == LinkKind.Unknown)
            throw new ReviewTargetException(UnknownEnd(relative, answer.Link));

        return answer.RealPath;
    }

    // the folder named may be the link itself, or lie behind it
    private static string UnknownEnd(string relative, string link)
    {
        if(string.Equals(relative, link, StringComparison.Ordinal))
            return $"'{relative}' is a link, and where it leads cannot be read";

        return $"'{relative}' lies behind the link {link}, and where that link leads cannot be read";
    }
}