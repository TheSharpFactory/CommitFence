using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Code;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// A toolchain that falls over when it is run.
/// </summary>
internal sealed class ThrowingToolchain : IToolchain
{
    public IReadOnlyList<ChangedFile> FilesOfConcern(string treeFolder, IReadOnlyList<ChangedFile> files)
    {
        return files;
    }

    public bool IsProjectFile(string path)
    {
        // Project extensions on Windows can have any capitalization.
        return path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
    }

    public ToolchainResult Run(ToolchainRequest request)
    {
        throw new InvalidOperationException("the toolchain fell over");
    }

    public void Forget(string treeFolder)
    {
        // this toolchain keeps nothing
    }
}