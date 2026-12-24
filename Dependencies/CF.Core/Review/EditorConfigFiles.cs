using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// The texts of the .editorconfig files that apply to a source file, from one store of one review. Only the folders from
/// the file's up to the repository's are asked, one exact path each, and nothing is listed or searched. What each folder
/// gives, also that it gives nothing, is kept for as long as this instance lives, so a review takes a new one.
/// </summary>
internal sealed class EditorConfigFiles
{
    private static string FileName { get; } = ".editorconfig";

    private readonly IProjectFileStore _store;
    private readonly string _root;
    private readonly Func<string, bool> _isRoot;

    // by the folder's path as it is spelled: another spelling is another answer, as the paths in it are spelled so too
    private readonly Dictionary<string, IReadOnlyList<ProjectFileText>> _chains =
        new Dictionary<string, IReadOnlyList<ProjectFileText>>(StringComparer.Ordinal);

    /// <summary>
    /// Starts with nothing read.
    /// </summary>
    /// <param name="store">Where the review reads its files.</param>
    /// <param name="repositoryFolder">The repository's folder: nothing above it is read.</param>
    /// <param name="isRoot">Whether the text of a file says that no file above it applies.</param>
    public EditorConfigFiles(IProjectFileStore store, string repositoryFolder, Func<string, bool> isRoot)
    {
        _store = store;
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(repositoryFolder));
        _isRoot = isRoot;
    }

    /// <summary>
    /// The files that apply to a source file, outermost first. The source file itself need not exist.
    /// </summary>
    /// <param name="absoluteSourcePath">
    /// The source file's full path. The paths returned start with the repository's folder as this instance was given it and
    /// go on as this path spells the folders below, so a source path to compare with them is spelled the same way.
    /// </param>
    /// <returns>The files; empty when there are none or the source file is not inside the repository's folder.</returns>
    /// <exception cref="AnalysisNotReadyException">A file of the working folder is a link or cannot be read.</exception>
    public IReadOnlyList<ProjectFileText> ForFile(string absoluteSourcePath)
    {
        var relative = Path.GetRelativePath(_root, Path.GetFullPath(absoluteSourcePath));

        if(!IsInside(relative))
            return Array.Empty<ProjectFileText>();

        return ChainOf(Path.GetDirectoryName(Path.Join(_root, relative)));
    }

    private static bool IsInside(string relative)
    {
        if(Path.IsPathRooted(relative))
            return false;

        if(string.Equals(relative, ".", StringComparison.Ordinal) || string.Equals(relative, "..", StringComparison.Ordinal))
            return false;

        return !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    private IReadOnlyList<ProjectFileText> ChainOf(string folder)
    {
        if(_chains.TryGetValue(folder, out var known))
            return known;

        var path = Path.Join(folder, FileName);
        var text = _store.ReadConfig(_root, path);
        var endsHere = string.Equals(folder, _root, StringComparison.Ordinal) || (text != null && _isRoot(text));
        var chain = endsHere ? Array.Empty<ProjectFileText>() : ChainOf(Path.GetDirectoryName(folder));

        if(text != null)
            chain = With(chain, new ProjectFileText(path, text));

        _chains.Add(folder, chain);

        return chain;
    }

    private static IReadOnlyList<ProjectFileText> With(IReadOnlyList<ProjectFileText> outer, ProjectFileText inner)
    {
        var chain = new List<ProjectFileText>(outer.Count + 1);

        chain.AddRange(outer);
        chain.Add(inner);

        return chain;
    }
}