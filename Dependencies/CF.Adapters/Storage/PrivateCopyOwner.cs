using System;
using System.IO;
using System.Text;
using CF.Core.Ports;

namespace CF.Adapters.Storage;

/// <summary>
/// Reads and writes the small text file inside a repository's data folder that records which repository it belongs to.
/// </summary>
internal static class PrivateCopyOwner
{
    private static readonly UTF8Encoding _utf8WithoutBom = new UTF8Encoding(false);

    public static string FileName { get; } = "repository.txt";

    private static string GitDirectoryPrefix { get; } = "git-directory=";

    private static string WorkFolderPrefix { get; } = "work-folder=";

    public static void TryWrite(string dataFolder, RepositoryLocation repository)
    {
        if(string.IsNullOrWhiteSpace(dataFolder) || repository == null)
            return;

        if(string.IsNullOrWhiteSpace(repository.GitDirectory) || string.IsNullOrWhiteSpace(repository.WorkFolder))
            return;

        var temporaryPath = (string)null;

        try
        {
            var gitDirectory = Path.GetFullPath(repository.GitDirectory);
            var workFolder = Path.GetFullPath(repository.WorkFolder);
            var content = FormatRecord(gitDirectory, workFolder);
            var path = Path.Combine(dataFolder, FileName);

            if(Directory.Exists(path) || FolderRemoval.IsExistingLinkOrInaccessible(path))
                return;

            if(HasSameContent(path, content))
                return;

            var candidate = Path.Combine(dataFolder, FileName + "." + Guid.NewGuid().ToString("N") + ".new");

            File.WriteAllText(candidate, content, _utf8WithoutBom);
            temporaryPath = candidate;
            File.Move(temporaryPath, path, true);
            temporaryPath = null;
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException || exception is NotSupportedException)
        {
            // Recording the owner never fails a review; leave any failure for the next move.
            if(temporaryPath != null)
                FolderRemoval.TryDeleteFile(temporaryPath);
        }
    }

    public static RepositoryLocation TryRead(string dataFolder)
    {
        if(string.IsNullOrWhiteSpace(dataFolder))
            return null;

        var path = Path.Combine(dataFolder, FileName);

        if(!File.Exists(path) || FolderRemoval.IsLinkOrInaccessible(path))
            return null;

        var text = TryReadText(path);

        if(text == null)
            return null;

        return ParseRecord(text);
    }

    private static string FormatRecord(string gitDirectory, string workFolder)
    {
        return GitDirectoryPrefix + gitDirectory + "\n" + WorkFolderPrefix + workFolder + "\n";
    }

    private static bool HasSameContent(string path, string expectedContent)
    {
        if(!File.Exists(path))
            return false;

        var existing = TryReadText(path);

        if(existing == null)
            return false;

        return string.CompareOrdinal(existing, expectedContent) == 0;
    }

    private static string TryReadText(string path)
    {
        try
        {
            return File.ReadAllText(path, Encoding.UTF8);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static RepositoryLocation ParseRecord(string text)
    {
        var gitDirectory = (string)null;
        var workFolder = (string)null;
        var remaining = text.AsSpan();

        while(remaining.Length > 0)
        {
            var end = remaining.IndexOf('\n');
            var line = end < 0 ? remaining : remaining.Slice(0, end);

            remaining = end < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(end + 1);
            line = line.TrimEnd('\r');

            if(line.Length == 0)
                continue;

            if(line.StartsWith(GitDirectoryPrefix.AsSpan(), StringComparison.Ordinal))
            {
                if(gitDirectory != null)
                    return null;

                gitDirectory = line.Slice(GitDirectoryPrefix.Length).ToString();
                continue;
            }

            if(line.StartsWith(WorkFolderPrefix.AsSpan(), StringComparison.Ordinal))
            {
                if(workFolder != null)
                    return null;

                workFolder = line.Slice(WorkFolderPrefix.Length).ToString();
                continue;
            }

            return null;
        }

        if(string.IsNullOrWhiteSpace(gitDirectory) || string.IsNullOrWhiteSpace(workFolder))
            return null;

        if(!Path.IsPathFullyQualified(gitDirectory) || !Path.IsPathFullyQualified(workFolder))
            return null;

        return new RepositoryLocation(workFolder, gitDirectory);
    }
}