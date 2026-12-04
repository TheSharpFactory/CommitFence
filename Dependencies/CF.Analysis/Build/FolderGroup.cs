using System;
using System.Collections.Generic;

namespace CF.Analysis.Build;

/// <summary>
/// The files of a folder whose projects add the same global usings, judged in one compilation that has those usings.
/// </summary>
internal sealed class FolderGroup
{
    private readonly List<string> _files = new List<string>();
    private string _firstFolder;

    public FolderGroup(IReadOnlyList<string> lines)
    {
        Lines = lines;
        Sources = Array.Empty<string>();
    }

    /// <summary>The global usings the files share.</summary>
    public IReadOnlyList<string> Lines { get; }

    /// <summary>The full path of each file, in the order they were added.</summary>
    public IReadOnlyList<string> Files
    {
        get { return _files; }
    }

    /// <summary>The full path of each file of the folder the compilation of the group reads, in ordinal order.</summary>
    public IReadOnlyList<string> Sources { get; private set; }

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
    /// Sets the files of the folder the compilation of the group reads.
    /// </summary>
    /// <param name="sources">The full path of each file, in ordinal order.</param>
    public void ReadWith(IReadOnlyList<string> sources)
    {
        Sources = sources;
    }

    /// <summary>
    /// Orders the groups so that the larger comes first: more files, or as many and the ordinal first project folder.
    /// </summary>
    /// <param name="left">One group.</param>
    /// <param name="right">The other group.</param>
    /// <returns>Below zero when the left group comes first, above zero when the right one does, zero for the same group.</returns>
    public static int LargerFirst(FolderGroup left, FolderGroup right)
    {
        if(ReferenceEquals(left, right))
            return 0;

        return left.IsLargerThan(right) ? -1 : 1;
    }

    private bool IsLargerThan(FolderGroup other)
    {
        if(_files.Count != other._files.Count)
            return _files.Count > other._files.Count;

        return string.CompareOrdinal(_firstFolder, other._firstFolder) < 0;
    }
}