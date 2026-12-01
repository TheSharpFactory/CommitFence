using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// One comment of a text cut into its lines: the text between line endings, where a carriage return and line feed, a lone
/// carriage return and a lone line feed are each one line ending. The line ending that closes the comment ends no line.
/// </summary>
internal sealed class CommentLines
{
    public CommentLines(SyntaxTrivia trivia)
    {
        Trivia = trivia;
        Text = trivia.ToFullString();
        Lines = Cut(Text);
    }

    /// <summary>The comment as the syntax tree has it.</summary>
    public SyntaxTrivia Trivia { get; }

    /// <summary>The comment as it stands in the text.</summary>
    public string Text { get; }

    /// <summary>The lines of the comment, each without its line ending.</summary>
    public IReadOnlyList<string> Lines { get; }

    private static List<string> Cut(string text)
    {
        var lines = new List<string>();
        var rest = text.AsSpan();

        while(rest.Length > 0)
        {
            var end = EndOfLine(rest);

            lines.Add(rest.Slice(0, end).ToString());

            if(end == rest.Length)
                break;

            rest = rest.Slice(end + EndingLength(rest, end));
        }

        return lines;
    }

    private static int EndOfLine(ReadOnlySpan<char> text)
    {
        for(var i = 0; i < text.Length; i++)
        {
            if(text[i] == '\r' || text[i] == '\n')
                return i;
        }

        return text.Length;
    }

    private static int EndingLength(ReadOnlySpan<char> text, int position)
    {
        if(text[position] == '\r' && position + 1 < text.Length && text[position + 1] == '\n')
            return 2;

        return 1;
    }
}