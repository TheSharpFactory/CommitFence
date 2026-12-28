using System;
using System.Collections.Generic;
using System.IO;

namespace CF.Core.Rules;

/// <summary>
/// The folders of a repository that a review leaves out: always the ones named .git, bin and obj, at any depth, which hold
/// what git and a build write, and those the settings name. A pattern is a literal folder path relative to the repository,
/// such as <c>src/Generated</c>, or <c>**/</c> followed by one, such as <c>**/out</c>, which names that folder at any depth,
/// the repository's top included. A pattern leaves out its folder and everything under it, matched on whole path segments.
/// Paths are compared the way the file system of this machine tells them apart: without regard to case on Windows. The
/// patterns are only compared as text; the disk is never read.
/// </summary>
public sealed class FolderExclusions
{
    private static string RecursivePrefix { get; } = "**/";

    private static readonly string[] _builtInFolders = new string[] { ".git", "bin", "obj" };

    private readonly string _repositoryFolder;
    private readonly List<string> _anchored = new List<string>();
    private readonly List<string> _anywhere = new List<string>();
    private readonly StringComparison _comparison;

    /// <summary>
    /// Reads the patterns. Back slashes count as forward slashes and a trailing slash is ignored; a pattern that names no folder
    /// adds nothing to the built-in folders.
    /// </summary>
    /// <param name="repositoryFolder">The absolute path of the repository's top folder.</param>
    /// <param name="patterns">The folder patterns, already validated by the settings that hold them; none leaves out the
    /// built-in folders alone.</param>
    public FolderExclusions(string repositoryFolder, IReadOnlyList<string> patterns)
    {
        _comparison = PathComparison();
        _repositoryFolder = NormalizedPath(repositoryFolder).TrimEnd('/');

        for(var i = 0; i < patterns.Count; i++)
        {
            AddPattern(patterns[i]);
        }
    }

    /// <summary>
    /// Whether a folder of this name is left out of every review, wherever it lies below the folder under review and whatever
    /// the settings say.
    /// </summary>
    /// <param name="name">The folder's own name, without a path.</param>
    /// <returns><see langword="true"/> for .git, bin and obj, spelled as the file system of this machine tells names apart.</returns>
    public static bool IsBuiltInFolder(ReadOnlySpan<char> name)
    {
        var comparison = PathComparison();

        foreach(var folder in _builtInFolders)
        {
            if(name.Equals(folder.AsSpan(), comparison))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether a file lies in a folder that is left out. A file is never left out because its own name matches a pattern.
    /// </summary>
    /// <param name="repositoryRelativePath">The file's path relative to the repository's top folder, as git gives it.</param>
    /// <returns><see langword="true"/> when one of the file's folders is left out.</returns>
    public bool ExcludesFile(string repositoryRelativePath)
    {
        var path = NormalizedPath(repositoryRelativePath).AsSpan();
        var lastSlash = path.LastIndexOf('/');

        if(lastSlash <= 0)
            return false;

        return ExcludesRelativeFolder(path.Slice(0, lastSlash));
    }

    /// <summary>
    /// Whether a folder is left out, itself or because a folder above it is. The repository's top folder and every folder
    /// outside the repository are never left out.
    /// </summary>
    /// <param name="absoluteFolder">The folder's absolute path.</param>
    /// <returns><see langword="true"/> when the folder or one above it inside the repository is left out.</returns>
    public bool ExcludesFolder(string absoluteFolder)
    {
        var folder = NormalizedPath(absoluteFolder).AsSpan().TrimEnd('/');
        var root = _repositoryFolder.AsSpan();

        if(folder.Length <= root.Length + 1 || !folder.StartsWith(root, _comparison) || folder[root.Length] != '/')
            return false;

        return ExcludesRelativeFolder(folder.Slice(root.Length + 1));
    }

    /// <summary>
    /// Whether a folder, or one above it as far as the path goes, has the name of a built-in folder. Of an absolute path this
    /// also looks above the repository, so it only says that the folder may be left out.
    /// </summary>
    /// <param name="folder">The folder's path, relative or absolute.</param>
    /// <returns><see langword="true"/> when one part of the path is a built-in folder's name.</returns>
    internal static bool NamesBuiltInFolder(string folder)
    {
        return HasBuiltInPart(NormalizedPath(folder).AsSpan());
    }

    private static bool HasBuiltInPart(ReadOnlySpan<char> folder)
    {
        var rest = folder;

        while(true)
        {
            var slash = rest.IndexOf('/');

            if(slash < 0)
                return IsBuiltInFolder(rest);

            if(IsBuiltInFolder(rest.Slice(0, slash)))
                return true;

            rest = rest.Slice(slash + 1);
        }
    }

    private void AddPattern(string pattern)
    {
        var normalized = pattern.Replace('\\', '/').AsSpan();
        var anywhere = normalized.StartsWith(RecursivePrefix.AsSpan(), StringComparison.Ordinal);

        if(anywhere)
            normalized = normalized.Slice(RecursivePrefix.Length);

        normalized = normalized.TrimEnd('/');

        if(normalized.Length == 0)
            return;

        if(anywhere)
        {
            _anywhere.Add(normalized.ToString());
        }
        else
        {
            _anchored.Add(normalized.ToString());
        }
    }

    private bool ExcludesRelativeFolder(ReadOnlySpan<char> folder)
    {
        if(HasBuiltInPart(folder))
            return true;

        for(var i = 0; i < _anchored.Count; i++)
        {
            if(IsFolderOrBelow(folder, _anchored[i].AsSpan()))
                return true;
        }

        for(var i = 0; i < _anywhere.Count; i++)
        {
            if(IsAtAnyDepth(folder, _anywhere[i].AsSpan()))
                return true;
        }

        return false;
    }

    private bool IsAtAnyDepth(ReadOnlySpan<char> folder, ReadOnlySpan<char> literal)
    {
        var rest = folder;

        while(true)
        {
            if(IsFolderOrBelow(rest, literal))
                return true;

            var slash = rest.IndexOf('/');

            if(slash < 0)
                return false;

            rest = rest.Slice(slash + 1);
        }
    }

    private bool IsFolderOrBelow(ReadOnlySpan<char> folder, ReadOnlySpan<char> literal)
    {
        if(!folder.StartsWith(literal, _comparison))
            return false;

        return folder.Length == literal.Length || folder[literal.Length] == '/';
    }

    private static string NormalizedPath(string path)
    {
        return path.Replace(Path.DirectorySeparatorChar, '/');
    }

    private static StringComparison PathComparison()
    {
        if(OperatingSystem.IsWindows())
            return StringComparison.OrdinalIgnoreCase;

        return StringComparison.Ordinal;
    }
}