using System.Collections.Generic;

namespace CF.Analysis;

/// <summary>
/// The .NET found on this machine: its installation folder and the reference assemblies of its newest pack.
/// </summary>
internal sealed class InstalledDotnet
{
    public InstalledDotnet(string root, IReadOnlyList<string> assemblies)
    {
        Root = root;
        Assemblies = assemblies;
    }

    /// <summary>The installation folder; null when no .NET was found.</summary>
    public string Root { get; }

    /// <summary>The full path of each reference assembly, in ordinal order; empty when no .NET was found.</summary>
    public IReadOnlyList<string> Assemblies { get; }
}