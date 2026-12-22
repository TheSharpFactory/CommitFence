using System;
using System.Collections.Generic;
using System.Text;

namespace CF.Core.Changes;

/// <summary>
/// Reads the unified diff git writes (with no context lines and with rename detection) into the files it changes and
/// the lines of each that changed.
/// </summary>
public static class UnifiedDiffParser
{
    private static string FilePrefix { get; } = "diff --git ";
    private static string HunkPrefix { get; } = "@@ -";
    private static string HunkRangeSeparator { get; } = " +";
    private static string HunkEnd { get; } = " @@";
    private static string NewFilePrefix { get; } = "+++ ";
    private static string OldFilePrefix { get; } = "--- ";
    private static string RenameFromPrefix { get; } = "rename from ";
    private static string RenameToPrefix { get; } = "rename to ";
    private static string NewFileModePrefix { get; } = "new file mode";
    private static string DeletedFileModePrefix { get; } = "deleted file mode";
    private static string NoFile { get; } = "/dev/null";
    private static string BinaryPrefix { get; } = "Binary files ";
    private static char Backslash { get; } = '\\';

    /// <summary>
    /// Reads the diff. The function gives the identifier of the language that owns a path, or nothing.
    /// </summary>
    /// <param name="diff">The text git wrote for the diff, with its lines ended by a line feed or by a carriage return and a line feed.</param>
    /// <param name="languageOf">Gives the identifier of the language that owns a path, or nothing when no language does.</param>
    /// <returns>One entry for each file the diff names, in the order the diff names them, with the lines that changed in it.</returns>
    public static IReadOnlyList<ChangedFile> Parse(string diff, Func<string, string> languageOf)
    {
        var files = new List<ChangedFile>();
        var current = (DiffFileBuilder)null;
        var remaining = diff.AsSpan();

        // The empty piece after the last line feed is not a line, so the loop ends when nothing is left.
        while(remaining.Length > 0)
        {
            var end = remaining.IndexOf('\n');
            var rawLine = end < 0 ? remaining : remaining.Slice(0, end);
            var line = rawLine.TrimEnd('\r');

            remaining = end < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(end + 1);

            if(line.StartsWith(FilePrefix, StringComparison.Ordinal))
            {
                AddFinished(files, current, languageOf);
                current = new DiffFileBuilder(ReadPathOfHeader(line));
                continue;
            }

            if(current != null)
                ReadLine(current, line);
        }

        AddFinished(files, current, languageOf);

        return files;
    }

    private static void ReadLine(DiffFileBuilder current, ReadOnlySpan<char> line)
    {
        if(current.InHunk)
        {
            CountHunkLine(current, line);
            return;
        }

        if(line.StartsWith(NewFileModePrefix, StringComparison.Ordinal))
        {
            current.Status = ChangeStatus.Added;
        }
        else if(line.StartsWith(DeletedFileModePrefix, StringComparison.Ordinal))
        {
            current.Status = ChangeStatus.Deleted;
        }
        else if(line.StartsWith(RenameFromPrefix, StringComparison.Ordinal))
        {
            current.RenamedFrom = UnquotePath(line.Slice(RenameFromPrefix.Length));
        }
        else if(line.StartsWith(RenameToPrefix, StringComparison.Ordinal))
        {
            ReadRename(current, line);
        }
        else if(line.StartsWith(OldFilePrefix, StringComparison.Ordinal))
        {
            ReadOldFile(current, line);
        }
        else if(line.StartsWith(NewFilePrefix, StringComparison.Ordinal))
        {
            ReadNewFile(current, line);
        }
        else if(line.StartsWith(HunkPrefix, StringComparison.Ordinal))
        {
            ReadHunk(current, line);
        }
        else if(line.StartsWith(BinaryPrefix, StringComparison.Ordinal))
        {
            current.IsWithoutLines = true;
        }
    }

    private static void CountHunkLine(DiffFileBuilder current, ReadOnlySpan<char> line)
    {
        if(line.StartsWith('\\'))
            return;

        if(!line.StartsWith('+'))
            current.OldLinesLeft--;

        if(!line.StartsWith('-'))
            current.NewLinesLeft--;
    }

    private static void ReadRename(DiffFileBuilder current, ReadOnlySpan<char> line)
    {
        current.Status = ChangeStatus.Renamed;
        current.Path = UnquotePath(line.Slice(RenameToPrefix.Length));
    }

    private static void ReadOldFile(DiffFileBuilder current, ReadOnlySpan<char> line)
    {
        var text = ReadPathText(line.Slice(OldFilePrefix.Length));

        if(!text.SequenceEqual(NoFile))
            current.OldPath = StripPrefix(UnquotePath(text));
    }

    private static void ReadNewFile(DiffFileBuilder current, ReadOnlySpan<char> line)
    {
        var text = ReadPathText(line.Slice(NewFilePrefix.Length));

        if(text.SequenceEqual(NoFile))
        {
            current.Status = ChangeStatus.Deleted;

            if(current.OldPath != null)
                current.Path = current.OldPath;

            return;
        }

        current.Path = StripPrefix(UnquotePath(text));
    }

    private static void ReadHunk(DiffFileBuilder current, ReadOnlySpan<char> line)
    {
        var remaining = line.Slice(HunkPrefix.Length);

        if(!TryReadHunkRange(ref remaining, out _, out var oldCount, out _))
            return;

        if(!remaining.StartsWith(HunkRangeSeparator, StringComparison.Ordinal))
            return;

        remaining = remaining.Slice(HunkRangeSeparator.Length);

        if(!TryReadHunkRange(ref remaining, out var newStart, out var newCount, out var newEnd))
            return;

        if(!remaining.StartsWith(HunkEnd, StringComparison.Ordinal))
            return;

        current.OldLinesLeft = oldCount;
        current.NewLinesLeft = newCount;

        if(newCount == 0)
        {
            current.ChangedLines.Add(LineRange.ForRemovalAfter(newStart));
        }
        else
        {
            current.ChangedLines.Add(LineRange.ForLines(newStart, newEnd));
        }
    }

    private static bool TryReadHunkRange(ref ReadOnlySpan<char> remaining, out int start, out int count, out int end)
    {
        count = 1;
        end = 0;

        if(!TryReadHunkNumber(ref remaining, out start))
            return false;

        if(remaining.StartsWith(','))
        {
            remaining = remaining.Slice(1);

            if(!TryReadHunkNumber(ref remaining, out count))
                return false;
        }

        if(start == 0 && count != 0)
            return false;

        end = count == 0 ? start : checked(start + (count - 1));
        return true;
    }

    private static bool TryReadHunkNumber(ref ReadOnlySpan<char> remaining, out int value)
    {
        value = 0;
        var length = 0;

        while(length < remaining.Length && char.IsAsciiDigit(remaining[length]))
        {
            var digit = remaining[length] - '0';

            value = checked((value * 10) + digit);
            length++;
        }

        remaining = remaining.Slice(length);
        return length > 0;
    }

    private static void AddFinished(List<ChangedFile> files, DiffFileBuilder current, Func<string, string> languageOf)
    {
        if(current == null)
            return;

        var previousPath = current.Status == ChangeStatus.Renamed ? current.RenamedFrom : null;

        if(current.IsWithoutLines && current.Status != ChangeStatus.Deleted)
            current.ChangedLines.Add(LineRange.ForWholeFile());

        files.Add(new ChangedFile
        {
            Path = current.Path,
            Language = languageOf(current.Path),
            Status = current.Status,
            ChangedLines = current.ChangedLines,
            PreviousPath = previousPath
        });
    }

    private static string ReadPathOfHeader(ReadOnlySpan<char> line)
    {
        var text = line.Slice(FilePrefix.Length);
        var separator = text.LastIndexOf(" b/", StringComparison.Ordinal);

        if(text.StartsWith('"') || separator < 0)
            return text.ToString();

        var namedTwice = ReadPathNamedTwice(text);

        if(namedTwice != null)
            return namedTwice;

        return text.Slice(separator + 3).ToString();
    }

    /// <summary>
    /// A file that was not renamed is named twice in the header, as <c>a/path b/path</c>, so each half of the text is
    /// its name, also when the name itself holds " b/". Nothing when the two halves differ (a rename, whose lines give
    /// the names).
    /// </summary>
    /// <remarks>
    /// Worked example, for the file <c>src b/Foo.cs</c> (12 characters): the text after "diff --git " is
    /// <c>a/src b/Foo.cs b/src b/Foo.cs</c>, which is 29 characters. Cut at the last " b/" it would give <c>Foo.cs</c>,
    /// which is wrong. Half of 29 is 14, and the character at index 14 is the one space between the two names:
    /// the 14 characters before it are <c>a/src b/Foo.cs</c> and the 14 after it are <c>b/src b/Foo.cs</c>. Without its
    /// "a/" the first half is <c>src b/Foo.cs</c>, and the second half is "b/" and that same name, so the text is
    /// such a header. Two equal names of n characters take 2n + 5 characters ("a/", "b/" and the space), which is
    /// always odd, so a text of even length cannot be such a header and gives nothing.
    /// </remarks>
    private static string ReadPathNamedTwice(ReadOnlySpan<char> text)
    {
        var half = text.Length / 2;

        if(text.Length % 2 == 0 || text[half] != ' ' || !text.StartsWith("a/", StringComparison.Ordinal))
            return null;

        var first = text.Slice(2, half - 2);
        var second = text.Slice(half + 1);

        if(second.StartsWith("b/", StringComparison.Ordinal) && second.Slice(2).SequenceEqual(first))
            return first.ToString();

        return null;
    }

    private static ReadOnlySpan<char> ReadPathText(ReadOnlySpan<char> text)
    {
        var tab = text.IndexOf('\t');

        if(tab < 0)
            return text;

        return text.Slice(0, tab);
    }

    private static string StripPrefix(string path)
    {
        if(path.Length > 2 && path[1] == '/')
            return path.AsSpan(2).ToString();

        return path;
    }

    private static string UnquotePath(ReadOnlySpan<char> text)
    {
        if(text.Length < 2 || !text.StartsWith('"') || !text.EndsWith('"'))
            return text.ToString();

        var bytes = new List<byte>();
        var inner = text.Slice(1, text.Length - 2);
        var index = 0;

        while(index < inner.Length)
            index = AppendUnquoted(bytes, inner, index);

        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    private static int AppendUnquoted(List<byte> bytes, ReadOnlySpan<char> inner, int index)
    {
        if(inner[index] != Backslash || index + 1 >= inner.Length)
        {
            var length = LengthOfPlainRun(inner, index);

            bytes.AddRange(Encoding.UTF8.GetBytes(inner.Slice(index, length).ToString()));

            return index + length;
        }

        var escaped = inner[index + 1];

        if(char.IsAsciiDigit(escaped) && index + 3 < inner.Length)
        {
            bytes.Add(Convert.ToByte(inner.Slice(index + 1, 3).ToString(), 8));

            return index + 4;
        }

        bytes.Add(UnescapeCharacter(escaped));

        return index + 2;
    }

    private static int LengthOfPlainRun(ReadOnlySpan<char> inner, int index)
    {
        var rest = inner.Slice(index + 1);
        var backslash = rest.IndexOf(Backslash);

        if(backslash < 0)
            return inner.Length - index;

        return backslash + 1;
    }

    private static byte UnescapeCharacter(char escaped)
    {
        if(escaped == 't')
            return (byte)'\t';

        if(escaped == 'n')
            return (byte)'\n';

        return (byte)escaped;
    }
}