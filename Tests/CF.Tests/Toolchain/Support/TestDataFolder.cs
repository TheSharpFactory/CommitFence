using CF.Core.Ports;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// A data folder inside a temporary folder.
/// </summary>
internal sealed class TestDataFolder : IDataFolder
{
    public TestDataFolder(string rootFolder)
    {
        RootFolder = rootFolder;
    }

    public string RootFolder { get; }
}