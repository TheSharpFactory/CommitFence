using System;
using System.IO;
using CF.Core.Ports;
using CF.Tests.Toolchain.Support;

namespace CF.Tests.Rules.Support;

/// <summary>
/// An SDK folder of the test, with the files from which the titles of the compiler's rules are read.
/// </summary>
internal sealed class FakeSdk : IDisposable
{
    private readonly TestFolder _folder = new TestFolder();

    public FakeSdk()
    {
        var sdk = Path.Combine(Root, SdkFolderRunner.Version, "Sdks", "Microsoft.NET.Sdk");

        TreeFiles.Write(sdk, Path.Combine("analyzers", "build", "config", "analysislevel_9_all.globalconfig"), "# CA1000: An older title of the analyzer\n");
        TreeFiles.Write(sdk, Path.Combine("analyzers", "build", "config", "analysislevel_11_all.globalconfig"), "# CA1000: Do not declare static members on generic types\n# CA1001: Disposable fields\n# CA1002: Do not expose generic lists\n# CA1050: Declare types in namespaces\n# CA1052: Static holder types\n# ZZ1000: Test analyzer\n");
        TreeFiles.Write(sdk, Path.Combine("codestyle", "cs", "build", "config", "analysislevelstyle_all.globalconfig"), "# IDE0005: Remove unnecessary using directives\n");
    }

    public string Root
    {
        get { return Path.Combine(_folder.Path, "sdk"); }
    }

    /// <summary>
    /// The dotnet command of a machine with this SDK, or of one without dotnet.
    /// </summary>
    public IProcessRunner Runner(bool isAvailable)
    {
        return new SdkFolderRunner(isAvailable ? Root : null);
    }

    public void Dispose()
    {
        _folder.Dispose();
    }
}