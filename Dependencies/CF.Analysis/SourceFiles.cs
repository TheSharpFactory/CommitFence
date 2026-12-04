using System.Collections.Generic;

namespace CF.Analysis;

/// <summary>
/// What a walk of a folder met: the C# files, the project files that say which folders are projects, and the files the
/// build of every project below their folder reads.
/// </summary>
internal sealed class SourceFiles
{
    public SourceFiles(IReadOnlyList<string> code, IReadOnlyList<string> projects, IReadOnlyList<string> sharedBuildFiles)
    {
        Code = code;
        Projects = projects;
        SharedBuildFiles = sharedBuildFiles;
    }

    /// <summary>The full path of each C# file, in ordinal order.</summary>
    public IReadOnlyList<string> Code { get; }

    /// <summary>The full path of each project file, in ordinal order.</summary>
    public IReadOnlyList<string> Projects { get; }

    /// <summary>The full path of each Directory.Build.props and Directory.Build.targets, in ordinal order.</summary>
    public IReadOnlyList<string> SharedBuildFiles { get; }
}