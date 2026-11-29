using System.Collections.Generic;

namespace CF.Core.Changes;

/// <summary>
/// The folder to review and the files the last commit holds under it.
/// </summary>
internal sealed class WholeFolderTarget
{
    public WholeFolderTarget(string folder, IReadOnlyList<string> paths)
    {
        Folder = folder;
        Paths = paths;
    }

    public string Folder { get; }

    public IReadOnlyList<string> Paths { get; }
}