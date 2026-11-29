using System.IO;
using System.Threading;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// Where a review keeps its logs: a new folder in the test's own folder each time.
/// </summary>
internal sealed class LogFoldersOfTest : IReviewLogs
{
    private readonly string _root;
    private int _count;

    public LogFoldersOfTest(string root)
    {
        _root = root;
    }

    public string CreateFolder(RepositoryLocation repository)
    {
        var folder = Path.Combine(_root, "log-" + Interlocked.Increment(ref _count));

        Directory.CreateDirectory(folder);
        return folder;
    }
}