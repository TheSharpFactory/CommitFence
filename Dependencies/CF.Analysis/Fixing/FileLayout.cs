using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing;

/// <summary>
/// How a file is laid out, read from the file itself and never from a setting: its indentation, its line endings and where
/// it puts its braces.
/// </summary>
internal sealed class FileLayout
{
    private static string FallbackStep { get; } = "    ";

    private static string FallbackEnding { get; } = "\n";

    private readonly SourceText _source;
    private readonly SyntaxNode _root;

    public FileLayout(SyntaxTree tree)
    {
        _source = tree.GetText();
        _root = tree.GetRoot();
    }

    /// <summary>The white space a line starts with: the line that holds the position.</summary>
    /// <param name="position">A position of the text.</param>
    public string IndentOf(int position)
    {
        var line = _source.Lines.GetLineFromPosition(position);
        var end = line.Start;

        while(end < line.End && IsBlankCharacter(_source[end]))
        {
            end++;
        }

        return _source.ToString(TextSpan.FromBounds(line.Start, end));
    }

    /// <summary>Whether the position is where a line starts.</summary>
    /// <param name="position">A position of the text.</param>
    public bool IsLineStart(int position)
    {
        return _source.Lines.GetLineFromPosition(position).Start == position;
    }

    /// <summary>Whether only spaces and tabs stand between two positions.</summary>
    /// <param name="start">Where to start looking.</param>
    /// <param name="end">Where to stop.</param>
    public bool IsBlank(int start, int end)
    {
        for(var i = start; i < end; i++)
        {
            if(!IsBlankCharacter(_source[i]))
                return false;
        }

        return true;
    }

    /// <summary>The position before the spaces and tabs that stand just before a position, not going before the floor.</summary>
    /// <param name="position">The position.</param>
    /// <param name="floor">The position not to go before.</param>
    public int BackOverBlanks(int position, int floor)
    {
        while(position > floor && IsBlankCharacter(_source[position - 1]))
        {
            position--;
        }

        return position;
    }

    /// <summary>The position after the spaces and tabs that stand just after a position, not going past the ceiling.</summary>
    /// <param name="position">The position.</param>
    /// <param name="ceiling">The position not to go past.</param>
    public int ForwardOverBlanks(int position, int ceiling)
    {
        while(position < ceiling && IsBlankCharacter(_source[position]))
        {
            position++;
        }

        return position;
    }

    /// <summary>The line the position is on.</summary>
    /// <param name="position">A position of the text.</param>
    public TextLine LineOf(int position)
    {
        return _source.Lines.GetLineFromPosition(position);
    }

    /// <summary>
    /// The line ending of the line that holds the position: a new line added after that line gets the same. The last line has
    /// none, and then the first line ending of the file is used, or a line feed when the file has none.
    /// </summary>
    /// <param name="position">A position of the text.</param>
    public string EndingAfter(int position)
    {
        var line = _source.Lines.GetLineFromPosition(position);

        if(line.EndIncludingLineBreak > line.End)
            return _source.ToString(TextSpan.FromBounds(line.End, line.EndIncludingLineBreak));

        return FirstEnding();
    }

    /// <summary>
    /// One step deeper than a line: the step the body already uses when it stands deeper on a line of its own; else the white
    /// space of the first indented line of the file; else four spaces.
    /// </summary>
    /// <param name="placeIndent">The white space of the line the place is on.</param>
    /// <param name="bodyPosition">Where the body starts.</param>
    public string StepFrom(string placeIndent, int bodyPosition)
    {
        var bodyIndent = IndentOf(bodyPosition);

        if(bodyIndent.Length > placeIndent.Length && bodyIndent.AsSpan().StartsWith(placeIndent.AsSpan()))
            return bodyIndent.AsSpan(placeIndent.Length).ToString();

        return FirstIndent();
    }

    /// <summary>Whether the file puts its opening braces on a line of their own: where its first braced block has it. A file with none does.</summary>
    public bool BraceOnOwnLine()
    {
        foreach(var token in _root.DescendantTokens())
        {
            if(token.IsKind(SyntaxKind.OpenBraceToken) && IsBlockBrace(token))
                return StartsItsLine(token);
        }

        return true;
    }

    private static bool IsBlockBrace(SyntaxToken token)
    {
        var parent = token.Parent;

        return parent is BlockSyntax || parent is BaseTypeDeclarationSyntax || parent is BaseNamespaceDeclarationSyntax || parent is SwitchStatementSyntax;
    }

    private bool StartsItsLine(SyntaxToken token)
    {
        var previous = token.GetPreviousToken();

        if(previous.IsKind(SyntaxKind.None))
            return true;

        return _source.Lines.GetLineFromPosition(previous.Span.End).LineNumber != _source.Lines.GetLineFromPosition(token.SpanStart).LineNumber;
    }

    private string FirstIndent()
    {
        foreach(var line in _source.Lines)
        {
            var indent = IndentOf(line.Start);

            if(indent.Length > 0 && indent.Length < line.End - line.Start)
                return indent;
        }

        return FallbackStep;
    }

    private string FirstEnding()
    {
        foreach(var line in _source.Lines)
        {
            if(line.EndIncludingLineBreak > line.End)
                return _source.ToString(TextSpan.FromBounds(line.End, line.EndIncludingLineBreak));
        }

        return FallbackEnding;
    }

    private static bool IsBlankCharacter(char character)
    {
        return character == ' ' || character == '\t';
    }
}