using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Ports;

namespace CF.Languages.CSharp.EditorConfig;

/// <summary>
/// The C# files of a repository folder, asked for only when a section's pattern does not match a file in the folder's
/// own top, as the paths relative to it with forward slashes.
/// </summary>
internal sealed class CSharpFileSet
{
    private static string Probe { get; } = "File.cs";

    private static readonly IReadOnlyList<string> _skippedFolders = new List<string> { ".git", "bin", "obj", "node_modules" };

    private readonly IFileSystem _fileSystem;
    private readonly string _repositoryFolder;
    private readonly Lazy<List<string>> _paths;

    public CSharpFileSet(IFileSystem fileSystem, string repositoryFolder)
    {
        _fileSystem = fileSystem;
        _repositoryFolder = repositoryFolder;
        _paths = new Lazy<List<string>>(Find);
    }

    /// <summary>
    /// Whether the pattern matches a C# file of the folder: a file of any name in its top, or one the folder holds.
    /// </summary>
    public bool Matches(SectionPattern pattern)
    {
        if(NamesAll(pattern))
            return true;

        foreach(var path in _paths.Value)
        {
            if(pattern.Matches(path))
                return true;
        }

        return false;
    }

    public static bool NamesAll(SectionPattern pattern)
    {
        return pattern.Matches(Probe) && pattern.Matches("a/b/File.cs");
    }

    public bool Overlaps(SectionPattern pattern, IEnumerable<FileRulePlace> earlier)
    {
        foreach(var path in _paths.Value)
        {
            if(!pattern.Matches(path))
                continue;

            foreach(var place in earlier)
            {
                if(place.Matches(path))
                    return true;
            }
        }

        return false;
    }

    private List<string> Find()
    {
        var relativePaths = new List<string>();

        foreach(var path in _fileSystem.FindFiles(_repositoryFolder, ".cs", _skippedFolders))
        {
            relativePaths.Add(Path.GetRelativePath(_repositoryFolder, path).Replace('\\', '/'));
        }

        return relativePaths;
    }
}