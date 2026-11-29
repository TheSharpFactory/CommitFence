using System;

namespace CF.Tests.Review.Support;

/// <summary>
/// Reports uncommitted work for a fixed edited path inside a target folder.
/// </summary>
internal sealed class EditedPathWorkCheck
{
    private readonly string _editedPath;

    public EditedPathWorkCheck(string editedPath)
    {
        _editedPath = editedPath;
    }

    public bool HasWork(string folder)
    {
        return _editedPath != null && (folder.Length == 0 || _editedPath.StartsWith(folder + "/", StringComparison.Ordinal));
    }
}