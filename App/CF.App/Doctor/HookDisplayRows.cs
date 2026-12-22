using System;
using System.Collections.Generic;
using CF.Core.Code;

namespace CF.App.Doctor;

/// <summary>Continues the generated hook command on display rows without changing its file or clipboard text.</summary>
internal static class HookDisplayRows
{
    public static IEnumerable<FileLine> For(FileLine line, string prefix = "")
    {
        var start = prefix.Length;
        var first = true;

        for(var at = NextBreak(line.Text, start); at >= 0; at = NextBreak(line.Text, start))
        {
            // A semicolon stays on the row it ends. The space after it, or the space before "||", is dropped.
            var end = line.Text[at] == ';' ? at + 1 : at;

            yield return first
                ? new FileLine(line.Number, line.Text.AsSpan().Slice(0, end).ToString())
                : ContinuationRow(line.Text.AsSpan().Slice(start, end - start), prefix.Length);
            start = end + 1;
            first = false;
        }

        yield return first
            ? new FileLine(line.Number, line.Text)
            : ContinuationRow(line.Text.AsSpan().Slice(start), prefix.Length);
    }

    // Skip quoted strings and keep the exit and closing brace together on the same display row.
    private static int NextBreak(ReadOnlySpan<char> text, int from)
    {
        for(var i = from; i < text.Length; i++)
        {
            var rest = text.Slice(i);

            if(rest.StartsWith("; ", StringComparison.Ordinal) && !rest.Slice(2).StartsWith("};", StringComparison.Ordinal))
                return i;

            if(rest.StartsWith(" ||", StringComparison.Ordinal))
                return i;

            if(text[i] == '"')
            {
                var length = text.Slice(i + 1).IndexOf('"');

                // A quote that is never closed is an ordinary character.
                if(length >= 0)
                    i += length + 1;
            }
        }

        return -1;
    }

    private static FileLine ContinuationRow(ReadOnlySpan<char> body, int prefixLength)
    {
        var indent = body.StartsWith("||", StringComparison.Ordinal) ? 2
            : body.StartsWith("exit 1; };", StringComparison.Ordinal) ? 7 : 0;

        return new FileLine(0, new string(' ', prefixLength + indent) + body.ToString());
    }
}