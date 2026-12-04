using System.Collections.Generic;

namespace CF.Analysis.Build;

/// <summary>
/// The files of a folder whose projects add the same global usings.
/// </summary>
internal sealed class FolderGroup
{
    private readonly List<string> _files = new List<string>();
    private string _firstFolder;

    public FolderGroup(IReadOnlyList<string> lines)
    {
        Lines = lines;
    }

    /// <summary>The global usings the files share.</summary>
    public IReadOnlyList<string> Lines { get; }

    /// <summary>The full path of each file, in the order they were added.</summary>
    public IReadOnlyList<string> Files
    {
        get { return _files; }
    }

    /// <summary>
    /// Adds a file.
    /// </summary>
    /// <param name="path">The full path of the file.</param>
    /// <param name="projectFolder">The full path of its project folder; null for code with no project, which comes first.</param>
    public void Add(string path, string projectFolder)
    {
        var folder = projectFolder == null ? string.Empty : projectFolder;

        if(_files.Count == 0 || string.CompareOrdinal(folder, _firstFolder) < 0)
            _firstFolder = folder;

        _files.Add(path);
    }

    /// <summary>
    /// Whether this group is taken before another: it has more files, or as many and the ordinal first project folder.
    /// </summary>
    /// <param name="other">The other group.</param>
    /// <returns>True when this group is taken.</returns>
    public bool IsLargerThan(FolderGroup other)
    {
        if(_files.Count != other._files.Count)
            return _files.Count > other._files.Count;

        return string.CompareOrdinal(_firstFolder, other._firstFolder) < 0;
    }
}