using System;
using CF.Core.Code;

namespace CF.Tests.Review.Support;

/// <summary>
/// A toolchain that knows the project files of the test language.
/// </summary>
internal sealed class FakeToolchain : IToolchain
{
    public bool IsProjectFile(string path)
    {
        // File extensions may vary in case on Windows paths.
        return path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
    }

    public bool IsSharedBuildFile(string path)
    {
        return false;
    }
}