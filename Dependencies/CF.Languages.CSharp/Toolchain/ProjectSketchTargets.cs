using System.Collections.Generic;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Mutable traversal state while sketching one project's imports and project references.
/// </summary>
internal sealed class ProjectSketchTargets
{
    private readonly HashSet<string> _seenReferences = new HashSet<string>(ToolchainPaths.Comparer);
    private readonly List<string> _references = new List<string>();

    public ProjectSketchTargets(string folder, Stack<string> pending)
    {
        Folder = folder;
        Pending = pending;
    }

    public string Folder { get; }

    public Stack<string> Pending { get; }

    public IReadOnlyList<string> References
    {
        get { return _references; }
    }

    public void AddReference(string path)
    {
        if(_seenReferences.Add(path))
            _references.Add(path);
    }
}