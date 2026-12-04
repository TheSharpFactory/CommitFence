using System.Collections.Generic;

namespace CF.Analysis.Build;

/// <summary>
/// How the reading of a whole folder judges its files: one group of files for each set of global usings their projects add,
/// each judged in its own compilation.
/// </summary>
internal sealed class FolderReading
{
    public FolderReading(IReadOnlyList<FolderGroup> groups)
    {
        Groups = groups;
    }

    /// <summary>The groups, the largest first; every file of the folder is in one of them.</summary>
    public IReadOnlyList<FolderGroup> Groups { get; }
}