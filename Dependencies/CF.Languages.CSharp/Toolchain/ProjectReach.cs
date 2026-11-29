using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Ports;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Finds projects whose build might see the change, plus the projects those builds require.
/// </summary>
internal sealed class ProjectReach
{
    private readonly IReadOnlyList<ProjectFile> _projects;
    private readonly HashSet<string> _knownPaths = new HashSet<string>(ToolchainPaths.Comparer);
    private readonly Dictionary<string, List<ProjectFile>> _dependents = new Dictionary<string, List<ProjectFile>>(ToolchainPaths.Comparer);
    private readonly HashSet<string> _selected = new HashSet<string>(ToolchainPaths.Comparer);

    public ProjectReach(IFileSystem files, ToolchainRequest request, IReadOnlyList<ProjectFile> projects)
    {
        _projects = projects;
        var reader = new ProjectSketch(files, request.TreeFolder);
        var changes = new HashSet<string>(ToolchainPaths.Comparer);

        foreach(var file in request.ChangedFiles)
        {
            changes.Add(ToolchainPaths.Combine(request.TreeFolder, file.Path));
            if(file.PreviousPath != null)
                changes.Add(ToolchainPaths.Combine(request.TreeFolder, file.PreviousPath));
        }

        var reachablePaths = new List<string>();

        foreach(var project in projects)
        {
            _knownPaths.Add(project.Path);
            var sketch = reader.Read(project, changes);

            foreach(var reference in sketch.References)
            {
                if(!_dependents.TryGetValue(reference, out var list))
                {
                    list = new List<ProjectFile>();
                    _dependents.Add(reference, list);
                }

                list.Add(sketch.Project);
            }

            if(sketch.Reachable)
                reachablePaths.Add(sketch.Project.Path);
        }

        Include(reachablePaths);
    }

    public void Include(IEnumerable<string> paths)
    {
        var pending = new Queue<string>(paths);

        while(pending.TryDequeue(out var path))
        {
            if(!_knownPaths.Contains(path) || !_selected.Add(path))
                continue;

            if(!_dependents.TryGetValue(path, out var dependents))
                continue;

            foreach(var dependent in dependents)
            {
                pending.Enqueue(dependent.Path);
            }
        }
    }

    public List<ProjectFile> Pending(IReadOnlySet<string> evaluated)
    {
        var pending = new List<ProjectFile>();

        foreach(var project in _projects)
        {
            if(_selected.Contains(project.Path) && !evaluated.Contains(project.Path))
                pending.Add(project);
        }

        return pending;
    }
}