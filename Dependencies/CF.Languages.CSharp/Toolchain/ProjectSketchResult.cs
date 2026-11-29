using System.Collections.Generic;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// The quick pre-evaluation summary of one project: whether a change may reach it and which other projects it references.
/// </summary>
internal sealed class ProjectSketchResult
{
    public ProjectSketchResult(ProjectFile project, bool reachable, IReadOnlyList<string> references)
    {
        Project = project;
        Reachable = reachable;
        References = references;
    }

    public ProjectFile Project { get; }

    public bool Reachable { get; }

    public IReadOnlyList<string> References { get; }
}