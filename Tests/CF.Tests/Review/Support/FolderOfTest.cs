using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// The data folder of a test.
/// </summary>
internal sealed class FolderOfTest : IDataFolder
{
    public FolderOfTest(string rootFolder)
    {
        RootFolder = rootFolder;
    }

    public string RootFolder { get; }
}