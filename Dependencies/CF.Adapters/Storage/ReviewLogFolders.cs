using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Collections;
using CF.Core.Ports;

namespace CF.Adapters.Storage;

/// <summary>
/// One new folder for each review's logs, inside the repository's data folder: <c>logs\&lt;time&gt;-&lt;random&gt;</c>.
/// </summary>
/// <remarks>
/// The few newest folders are kept for looking at what happened; older ones are removed.
/// </remarks>
public sealed class ReviewLogFolders : IReviewLogs
{
    private static int FoldersKept { get; } = 5;

    private readonly IDataFolder _dataFolder;

    /// <summary>
    /// Creates the store.
    /// </summary>
    /// <param name="dataFolder">Names the folder of the product's own data, where the logs live.</param>
    public ReviewLogFolders(IDataFolder dataFolder)
    {
        _dataFolder = dataFolder;
    }

    /// <inheritdoc />
    public string CreateFolder(RepositoryLocation repository)
    {
        var logs = Path.Combine(RepositoryDataFolder.For(_dataFolder.RootFolder, repository), "logs");

        Directory.CreateDirectory(logs);
        var random = Guid.NewGuid().ToString("N").AsSpan(0, 8).ToString();
        var folder = Path.Combine(logs, $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{random}");

        Directory.CreateDirectory(folder);
        RemoveOld(logs);

        return folder;
    }

    private static void RemoveOld(string logs)
    {
        var folders = new List<string>(Directory.EnumerateDirectories(logs));

        StableSort.Sort(folders, CompareNewestFirst);

        for(var i = FoldersKept; i < folders.Count; i++)
        {
            TryDelete(folders[i]);
        }
    }

    private static int CompareNewestFirst(string left, string right)
    {
        return string.CompareOrdinal(Path.GetFileName(right), Path.GetFileName(left));
    }

    private static void TryDelete(string folder)
    {
        try
        {
            Directory.Delete(folder, true);
        }
        catch(IOException)
        {
            // an old log that cannot be removed now is removed by a later review
        }
        catch(UnauthorizedAccessException)
        {
            // the same: leftovers never fail a review
        }
    }
}