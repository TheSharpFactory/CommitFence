using System;
using System.Collections.Generic;
using System.Text;

namespace CF.Core.Fixes;

/// <summary>The source text and byte conventions of one side of a fix.</summary>
internal sealed class FixSource
{
    private static readonly Encoding[] _markedEncodings =
        new Encoding[] { Encoding.UTF32, new UTF32Encoding(true, true), Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode };

    private static string NoEndings { get; } = "none";

    private static string WindowsEndings { get; } = "CRLF";

    private static string OldMacEndings { get; } = "CR";

    private static string UnixEndings { get; } = "LF";

    private static string MixedEndings { get; } = "mixed";

    /// <summary>The text, with every line ending made a line feed.</summary>
    public string Text { get; init; }

    /// <summary>The code page of the encoding the bytes were read with.</summary>
    public int CodePage { get; init; }

    /// <summary>Whether the bytes begin with a byte order mark.</summary>
    public bool HasMark { get; init; }

    /// <summary>The kind of line endings: none, CRLF, CR, LF or mixed.</summary>
    public string Endings { get; init; }

    /// <summary>Each line ending in order, one letter each: W for CRLF, R for CR, L for LF.</summary>
    public string EndingsInOrder { get; init; }

    public static FixSource Read(ReadOnlySpan<byte> bytes)
    {
        var encoding = Encoding.UTF8;
        var markLength = 0;

        foreach(var candidate in _markedEncodings)
        {
            if(!bytes.StartsWith(candidate.Preamble))
                continue;

            encoding = candidate;
            markLength = candidate.Preamble.Length;
            break;
        }

        var strict = Encoding.GetEncoding(encoding.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        var text = strict.GetString(bytes.Slice(markLength));
        var order = EndingsOf(text);

        return new FixSource
        {
            Text = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n'),
            CodePage = encoding.CodePage,
            HasMark = markLength != 0,
            Endings = DescribeEndings(order),
            EndingsInOrder = order
        };
    }

    /// <summary>
    /// Gives the lines a formatter added the file's own line ending. A formatter writes its new lines with the
    /// machine's ending, so a file that had one kind would come back mixed; a file that comes back with one kind
    /// (the formatter applying end_of_line) is left as it is.
    /// </summary>
    public static byte[] KeepEndings(byte[] before, byte[] after)
    {
        var original = Read(before);
        var formatted = Read(after);

        if(!MixedByTheFormatter(original, formatted))
            return after;

        var encoding = Encoding.GetEncoding(formatted.CodePage);
        var newline = string.CompareOrdinal(original.Endings, UnixEndings) == 0 ? "\n" : "\r\n";
        var body = encoding.GetBytes(formatted.Text.Replace("\n", newline, StringComparison.Ordinal));

        if(!formatted.HasMark)
            return body;

        var preamble = encoding.GetPreamble();
        var marked = new byte[preamble.Length + body.Length];

        preamble.CopyTo(marked, 0);
        body.CopyTo(marked, preamble.Length);

        return marked;
    }

    public static bool SameLines(FixSource before, FixSource after)
    {
        return string.Equals(WithoutFinalNewline(before.Text), WithoutFinalNewline(after.Text), StringComparison.Ordinal);
    }

    public static string DescribeChanges(FixSource before, FixSource after, bool only)
    {
        var details = new List<string>();

        if(string.CompareOrdinal(before.Endings, after.Endings) != 0)
        {
            details.Add($"the line endings of this file ({before.Endings} to {after.Endings})");
        }
        else if(string.CompareOrdinal(before.Endings, MixedEndings) == 0 && string.CompareOrdinal(before.EndingsInOrder, after.EndingsInOrder) != 0)
        {
            details.Add("the mixed line endings of this file");
        }
        else if(before.Text.EndsWith('\n') != after.Text.EndsWith('\n'))
        {
            details.Add("the final line ending of this file");
        }

        if(before.HasMark != after.HasMark || (before.HasMark && before.CodePage != after.CodePage))
            details.Add("its byte order mark");

        if(before.CodePage != after.CodePage)
            details.Add("its text encoding");

        return details.Count == 0 ? string.Empty : $"The fix changes {(only ? "only " : string.Empty)}{string.Join(" and ", details)}.";
    }

    // a file of one kind of ending that the formatter gave back mixed, in the same encoding and with the same mark
    private static bool MixedByTheFormatter(FixSource original, FixSource formatted)
    {
        var hadOneKind = string.CompareOrdinal(original.Endings, UnixEndings) == 0 || string.CompareOrdinal(original.Endings, WindowsEndings) == 0;

        if(!hadOneKind || string.CompareOrdinal(formatted.Endings, MixedEndings) != 0)
            return false;

        return formatted.CodePage == original.CodePage && formatted.HasMark == original.HasMark;
    }

    private static string EndingsOf(string text)
    {
        var endings = new StringBuilder();

        for(var i = 0; i < text.Length; i++)
        {
            if(text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                endings.Append('W');
                i++;
                continue;
            }

            if(text[i] == '\r')
            {
                endings.Append('R');
            }
            else if(text[i] == '\n')
            {
                endings.Append('L');
            }
        }

        return endings.ToString();
    }

    private static string WithoutFinalNewline(string text)
    {
        if(!text.EndsWith('\n'))
            return text;

        return text.AsSpan(0, text.Length - 1).ToString();
    }

    private static string DescribeEndings(string order)
    {
        if(order.Length == 0)
            return NoEndings;

        var first = order[0];

        foreach(var ending in order)
        {
            if(ending != first)
                return MixedEndings;
        }

        if(first == 'W')
            return WindowsEndings;

        if(first == 'R')
            return OldMacEndings;

        return UnixEndings;
    }
}