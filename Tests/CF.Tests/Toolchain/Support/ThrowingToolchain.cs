using System;
using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Code;

namespace CF.Tests.Toolchain.Support;

internal sealed class ThrowingToolchain : IToolchain
{
    public IReadOnlyList<ChangedFile> FilesOfConcern(string treeFolder, IReadOnlyList<ChangedFile> files)
    {
        return files;
    }

    public bool IsProjectFile(string path)
    {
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