using System.Collections.Generic;

namespace CF.Analysis.Build;

/// <summary>
/// What the reading of a whole folder takes in: the files read together, and the global usings they are read with.
/// </summary>
internal sealed class FolderReading
{
    public FolderReading(IReadOnlyList<string> files, IReadOnlyList<string> globalUsings)
    {
        Files = files;
        GlobalUsings = globalUsings;
    }

    /// <summary>The full path of each file read together, in ordinal order.</summary>
    public IReadOnlyList<string> Files { get; }

    /// <summary>The global usings of those files, each one line of C#.</summary>
    public IReadOnlyList<string> GlobalUsings { get; }
}