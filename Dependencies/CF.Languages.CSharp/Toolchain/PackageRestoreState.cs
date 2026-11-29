using System.Collections.Generic;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// The state of one package restore across the projects of a build plan.
/// </summary>
internal sealed class PackageRestoreState
{
    public PackageRestoreState(HashSet<string> plannedProjects, UnitGraph graph, string treeFolder, OfflinePackageSource source)
    {
        PlannedProjects = plannedProjects;
        Graph = graph;
        TreeFolder = treeFolder;
        Source = source;
        Restored = new HashSet<string>(ToolchainPaths.Comparer);
        Failures = new Dictionary<string, string>(ToolchainPaths.Comparer);
    }

    public HashSet<string> PlannedProjects { get; }

    public UnitGraph Graph { get; }

    public string TreeFolder { get; }

    public OfflinePackageSource Source { get; }

    public HashSet<string> Restored { get; }

    public Dictionary<string, string> Failures { get; }
}