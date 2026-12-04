using System;
using System.Collections.Generic;

namespace CF.Analysis.Build;

/// <summary>
/// The build files of one project file, in import order, and where the SDK's own list comes from.
/// </summary>
internal sealed class ProjectFiles
{
    public ProjectFiles(IReadOnlyList<BuildFile> files, Func<SdkUsingList> sdk)
    {
        Files = files;
        Sdk = sdk;
    }

    /// <summary>The files, in import order.</summary>
    public IReadOnlyList<BuildFile> Files { get; }

    /// <summary>Gives the SDK's own list.</summary>
    public Func<SdkUsingList> Sdk { get; }
}