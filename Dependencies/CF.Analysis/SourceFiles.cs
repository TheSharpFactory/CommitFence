using System.Collections.Generic;

namespace CF.Analysis;

/// <summary>
/// What a walk of a folder met: the C# files, and the project files that say which folders are projects.
/// </summary>
internal sealed class SourceFiles
{
    public SourceFiles(IReadOnlyList<string> code, IReadOnlyList<string> projects)
    {
        Code = code;
        Projects = projects;
    }

    /// <summary>The full path of each C# file, in ordinal order.</summary>
    public IReadOnlyList<string> Code { get; }

    /// <summary>The full path of each project file, in ordinal order.</summary>
    public IReadOnlyList<string> Projects { get; }
}