namespace CF.App.Review;

/// <summary>
/// How the copy of a file on disk stands to the text the review read: the same, changed (the code is found again on one line, or is
/// not found exactly once), gone, or not compared at all because it could not be read.
/// </summary>
internal enum SourceCopyState
{
    Same,
    Found,
    Lost,
    Gone,
    NotCompared
}

/// <summary>
/// What the comparison of the reviewed text with the copy on disk found.
/// </summary>
/// <param name="State">The state of the copy.</param>
/// <param name="Line">The line the code is on now: the finding's own line unless it was found on another. Meaningless when the code is
/// lost: the file then opens at its top.</param>
/// <param name="Disk">The lines of the copy on disk, trimmed, when the code was found on another line of it; nothing otherwise.</param>
internal sealed record SourceCopyAnswer(SourceCopyState State, int Line, IReadOnlyList<string>? Disk = null);

/// <summary>
/// Compares the text a review read with the file on disk, as the fix does before it writes: when the two differ the finding's
/// line may have moved, so the lines around it are looked for in the copy on disk.
/// </summary>
internal static class SourceCopy
{
    private const int _linesAround = 1;

    public static SourceCopyAnswer Compare(string? reviewed, string path, int line)
    {
        if(!File.Exists(path))
            return new SourceCopyAnswer(SourceCopyState.Gone, line);

        if(reviewed == null)
            return new SourceCopyAnswer(SourceCopyState.NotCompared, line);

        string disk;
        try
        {
            disk = File.ReadAllText(path);
        }
        catch(IOException)
        {
            return new SourceCopyAnswer(SourceCopyState.NotCompared, line);
        }
        catch(UnauthorizedAccessException)
        {
            return new SourceCopyAnswer(SourceCopyState.NotCompared, line);
        }

        if(string.Equals(disk, reviewed, StringComparison.Ordinal))
            return new SourceCopyAnswer(SourceCopyState.Same, line);

        var onDisk = Lines(disk);
        var found = FindAgain(Lines(reviewed), onDisk, line);
        return found == null ? new SourceCopyAnswer(SourceCopyState.Lost, line) : new SourceCopyAnswer(SourceCopyState.Found, found.Value, onDisk);
    }

    private static string[] Lines(string text)
    {
        return text.Split('\n').Select(line => line.Trim()).ToArray();
    }

    /// <summary>
    /// The line of the copy on disk where the finding's line and the lines beside it are found together, or nothing when they are
    /// not found or are found in more than one place: a block that occurs twice does not say which of the two it was.
    /// </summary>
    private static int? FindAgain(string[] reviewed, string[] disk, int line)
    {
        var first = Math.Max(0, line - 1 - _linesAround);
        var last = Math.Min(reviewed.Length - 1, line - 1 + _linesAround);
        var block = reviewed[first..(last + 1)];
        if(block.Length == 0 || block.All(text => text.Length == 0))
            return null;

        int? found = null;
        for(var start = 0; start + block.Length <= disk.Length; start++)
        {
            if(!block.AsSpan().SequenceEqual(disk.AsSpan(start, block.Length)))
                continue;

            if(found != null)
                return null;

            found = start + (line - 1 - first) + 1;
        }

        return found;
    }
}
