using System;
using System.Globalization;
using System.Text;

namespace CF.Cli.Console;

/// <summary>
/// Takes the absolute paths out of a message of the build or of git. Windows and Unix paths are both recognized on every
/// system, because a message may tell of another machine.
/// </summary>
internal static class SarifPathRedactor
{
    private static string FileScheme { get; } = "file://";
    private static string ServerStart { get; } = @"\\";

    // the characters, besides white space, that end each part of a path
    private static string FileUriStops { get; } = "\"'<>";
    private static string UnixStops { get; } = "\"'<>|*?()[]:,;/\\";
    private static string WindowsFolderStops { get; } = "\r\n\\/:*?\"<>|";
    private static string WindowsNameStops { get; } = "\\/:*?\"'<>|(),;]";

    // a slash after one of these is part of an address, a relative path or a name
    private static string NoUnixStartAfter { get; } = ".-/:<>~$%@\\";

    /// <summary>The text with every absolute path, quoted or not, with spaces in it or not, replaced by a word.</summary>
    public static string Redact(string text)
    {
        var redacted = Replace(text, SarifPathKind.Quoted);

        redacted = Replace(redacted, SarifPathKind.FileUri);
        redacted = Replace(redacted, SarifPathKind.Drive);
        redacted = Replace(redacted, SarifPathKind.Unc);
        return Replace(redacted, SarifPathKind.Unix);
    }

    private static string Replace(string text, SarifPathKind kind)
    {
        var characters = text.AsSpan();
        var builder = (StringBuilder)null;
        var copied = 0;
        var position = 0;

        while(position < characters.Length)
        {
            var end = EndOf(characters, position, kind);

            if(end == position)
            {
                position++;
                continue;
            }

            if(builder == null)
                builder = new StringBuilder(text.Length);

            builder.Append(characters.Slice(copied, position - copied)).Append(SarifPaths.OtherPlace);
            position = end;
            copied = end;
        }

        if(builder == null)
            return text;

        return builder.Append(characters.Slice(copied)).ToString();
    }

    // each of these gives the end of the path that starts at the given place, or that place when none starts there
    private static int EndOf(ReadOnlySpan<char> text, int start, SarifPathKind kind)
    {
        switch(kind)
        {
            case SarifPathKind.Quoted:
                return QuotedEnd(text, start);
            case SarifPathKind.FileUri:
                return FileUriEnd(text, start);
            case SarifPathKind.Drive:
                return DriveEnd(text, start);
            case SarifPathKind.Unc:
                return UncEnd(text, start);
            default:
                return UnixEnd(text, start);
        }
    }

    // a path in quotes ends at the closing quote, so a space inside it does not end it
    private static int QuotedEnd(ReadOnlySpan<char> text, int start)
    {
        var quote = text[start];

        if(quote != '"' && quote != '\'')
            return start;

        var inside = text.Slice(start + 1);

        if(!StartsAtRoot(inside))
            return start;

        var length = inside.IndexOfAny(quote, '\r', '\n');

        if(length < 0 || inside[length] != quote)
            return start;

        return start + length + 2;
    }

    private static bool StartsAtRoot(ReadOnlySpan<char> text)
    {
        if(text.StartsWith('/') || text.StartsWith(ServerStart, StringComparison.Ordinal))
            return true;

        return StartsWithDrive(text);
    }

    private static bool StartsWithDrive(ReadOnlySpan<char> text)
    {
        return text.Length > 2 && char.IsAsciiLetter(text[0]) && text[1] == ':' && IsSeparator(text[2]);
    }

    private static int FileUriEnd(ReadOnlySpan<char> text, int start)
    {
        if(!text.Slice(start).StartsWith(FileScheme, StringComparison.Ordinal))
            return start;

        return NameEnd(text, start + FileScheme.Length, FileUriStops);
    }

    private static int DriveEnd(ReadOnlySpan<char> text, int start)
    {
        if(!StartsWithDrive(text.Slice(start)))
            return start;

        if(start > 0 && IsWord(text[start - 1]))
            return start;

        return WindowsTailEnd(text, start + 3);
    }

    // the name of a server is taken out even when nothing follows it
    private static int UncEnd(ReadOnlySpan<char> text, int start)
    {
        if(!text.Slice(start).StartsWith(ServerStart, StringComparison.Ordinal))
            return start;

        var server = start + ServerStart.Length;
        var end = NameEnd(text, server, WindowsNameStops);

        if(end == server)
            return start;

        if(end < text.Length && IsSeparator(text[end]))
            return WindowsTailEnd(text, end + 1);

        return end;
    }

    /// <summary>
    /// The end of a Windows path from the place after one of its separators. A folder may hold spaces, because a separator
    /// follows it; the name at the end of the path may not.
    /// </summary>
    private static int WindowsTailEnd(ReadOnlySpan<char> text, int start)
    {
        var name = start;
        var next = NextFolder(text, name);

        while(next > name)
        {
            name = next;
            next = NextFolder(text, name);
        }

        return NameEnd(text, name, WindowsNameStops);
    }

    /// <summary>
    /// The place after the folder that starts here and its separator, or the start when this is no folder. White space at
    /// either end means that the words of the message, and perhaps another path, have begun.
    /// </summary>
    private static int NextFolder(ReadOnlySpan<char> text, int start)
    {
        var length = text.Slice(start).IndexOfAny(WindowsFolderStops);

        if(length < 1)
            return start;

        var end = start + length;

        if(!IsSeparator(text[end]) || StartsServerInList(text, end))
            return start;

        if(char.IsWhiteSpace(text[start]) || char.IsWhiteSpace(text[end - 1]))
            return start;

        return end + 1;
    }

    // in a list such as C:\a.dll;\\server\b.dll the separator belongs to the next path
    private static bool StartsServerInList(ReadOnlySpan<char> text, int separator)
    {
        var before = text[separator - 1];

        if(before != ';' && before != ',')
            return false;

        return text.Slice(separator).StartsWith(ServerStart, StringComparison.Ordinal);
    }

    // two folders deep at least, so that a word such as and/or or a lone /name is not taken for a place
    private static int UnixEnd(ReadOnlySpan<char> text, int start)
    {
        if(text[start] != '/')
            return start;

        if(start > 0 && (IsWord(text[start - 1]) || NoUnixStartAfter.Contains(text[start - 1])))
            return start;

        var first = start + 1;
        var name = first;
        var end = NameEnd(text, name, UnixStops);

        while(end > name && end < text.Length && text[end] == '/')
        {
            name = end + 1;
            end = NameEnd(text, name, UnixStops);
        }

        return name == first ? start : end;
    }

    private static int NameEnd(ReadOnlySpan<char> text, int start, string stops)
    {
        var end = start;

        while(end < text.Length && !char.IsWhiteSpace(text[end]) && !stops.Contains(text[end]))
        {
            end++;
        }

        return end;
    }

    private static bool IsSeparator(char value)
    {
        return value == '\\' || value == '/';
    }

    private static bool IsWord(char value)
    {
        if(char.IsLetterOrDigit(value))
            return true;

        var category = char.GetUnicodeCategory(value);

        return category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.ConnectorPunctuation;
    }
}