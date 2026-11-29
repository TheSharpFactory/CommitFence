using System;
using System.Collections.Generic;
using System.IO;

namespace CF.App.Review;

/// <summary>
/// Compares the text a review read with the file on disk, as the fix does before it writes: when the two differ the finding's
/// line may have moved, so the lines around it are looked for in the copy on disk.
/// </summary>
internal static class SourceCopy
{
    private static int LinesAround { get; } = 1;

    public static string ReviewedCopyMissing { get; } = "The reviewed copy is not available";

    public static SourceCopyAnswer Compare(string reviewed, string path, int line)
    {
        var disk = (string)null;

        try
        {
            disk = File.ReadAllText(path);
        }
        catch(Exception exception) when(exception is FileNotFoundException || exception is DirectoryNotFoundException)
        {
            return new SourceCopyAnswer { State = SourceCopyState.Gone, Line = line };
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return NotCompared(line, exception.Message);
        }

        if(reviewed == null)
            return NotCompared(line, ReviewedCopyMissing);

        if(string.Equals(disk, reviewed, StringComparison.Ordinal))
            return new SourceCopyAnswer { State = SourceCopyState.Same, Line = line };

        var onDisk = Lines(disk);
        var found = FindAgain(Lines(reviewed), onDisk, line);

        switch(found.Kind)
        {
            case SourceCopyMatchKind.Several:
                return new SourceCopyAnswer { State = SourceCopyState.Ambiguous, Line = line };
            case SourceCopyMatchKind.One:
                return AtLine(found.Line, line, onDisk);
            default:
                return new SourceCopyAnswer { State = SourceCopyState.Lost, Line = line };
        }
    }

    private static SourceCopyAnswer NotCompared(int line, string reason)
    {
        return new SourceCopyAnswer { State = SourceCopyState.NotCompared, Line = line, Reason = reason };
    }

    /// <summary>
    /// A block found on the line the finding is on is the same code, whether or not the file changed elsewhere; on another line it moved.
    /// </summary>
    private static SourceCopyAnswer AtLine(int found, int line, string[] onDisk)
    {
        if(found == line)
            return new SourceCopyAnswer { State = SourceCopyState.Same, Line = line, ChangedElsewhere = true };

        return new SourceCopyAnswer { State = SourceCopyState.Found, Line = found, Disk = onDisk };
    }

    private static string[] Lines(string text)
    {
        var lines = new List<string>();
        var content = text.AsSpan();

        foreach(var range in content.Split('\n'))
        {
            lines.Add(content.Slice(range.Start.Value, range.End.Value - range.Start.Value).Trim().ToString());
        }

        return lines.ToArray();
    }

    private static bool IsBlank(ReadOnlySpan<string> lines)
    {
        foreach(var line in lines)
        {
            if(line.Length > 0)
                return false;
        }

        return true;
    }

    /// <summary>
    /// The line of the copy on disk where the finding's line and the lines beside it are found together: none, one, or several
    /// (a block that occurs twice does not say which of the two it was).
    /// </summary>
    private static SourceCopyMatch FindAgain(string[] reviewed, string[] disk, int line)
    {
        var first = Math.Max(0, line - 1 - LinesAround);
        var last = Math.Min(reviewed.Length - 1, line - 1 + LinesAround);
        var block = reviewed.AsSpan().Slice(first, last + 1 - first);

        if(IsBlank(block))
            return new SourceCopyMatch(SourceCopyMatchKind.None);

        var found = new SourceCopyMatch(SourceCopyMatchKind.None);

        for(var i = 0; i + block.Length <= disk.Length; i++)
        {
            if(!block.SequenceEqual(disk.AsSpan(i, block.Length)))
                continue;

            if(found.Kind == SourceCopyMatchKind.One)
                return new SourceCopyMatch(SourceCopyMatchKind.Several);

            found = new SourceCopyMatch(SourceCopyMatchKind.One, i + (line - 1 - first) + 1);
        }

        return found;
    }
}