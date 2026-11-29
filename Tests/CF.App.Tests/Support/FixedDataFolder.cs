using CF.Core.Ports;

namespace CF.App.Tests.Support;

/// <summary>
/// A data folder that is the one the test gives.
/// </summary>
internal sealed class FixedDataFolder : IDataFolder
{
    public FixedDataFolder(string rootFolder)
    {
        RootFolder = rootFolder;
    }

    public string RootFolder { get; }
}