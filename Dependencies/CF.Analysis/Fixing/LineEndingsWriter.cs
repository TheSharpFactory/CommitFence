using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing;

/// <summary>
/// Writes how the lines of a file end: every line ending becomes a line feed or a carriage return and line feed. A file where
/// a line ending sits inside a string or a comment is left as it is, because the line ending is part of what the token says.
/// </summary>
internal sealed class LineEndingsWriter : IPropertyWriter
{
    private static string LineFeed { get; } = "lf";

    private static string CarriageReturnLineFeed { get; } = "crlf";

    private static IReadOnlyList<string> NoTokens { get; } = new List<string>();

    /// <inheritdoc />
    public string ArtifactType { get; } = CSharpNames.File;

    /// <inheritdoc />
    public string Property { get; } = FileType.LineEndings;

    /// <inheritdoc />
    public ReachableValues ReachableAt(Place place, IReadOnlyList<PropertyValue> named)
    {
        var current = place.Artifact.FindProperty(Property);
        var values = new List<ReachableValue>();

        if(current == null || current.Value.Type != PropertyValueType.Text)
            return ReachableValues.Of(values);

        if(string.CompareOrdinal(current.Value.Text, CSharpNames.None) == 0)
            return ReachableValues.Refused(WriterReasons.FileHasNoLineEnding());

        var crlf = new ReachableValue(PropertyValue.FromText(CarriageReturnLineFeed), true);
        var lf = new ReachableValue(PropertyValue.FromText(LineFeed), true);

        if(string.CompareOrdinal(current.Value.Text, LineFeed) == 0)
        {
            values.Add(crlf);
        }
        else if(string.CompareOrdinal(current.Value.Text, CarriageReturnLineFeed) == 0)
        {
            values.Add(lf);
        }
        else
        {
            AddBothByUse(place.Text, values, lf, crlf);
        }

        return ReachableValues.Of(values);
    }

    /// <inheritdoc />
    public IReadOnlyList<PropertyValue> ReachableAnywhere(IReadOnlyList<PropertyValue> named)
    {
        return new List<PropertyValue>
        {
            PropertyValue.FromText(LineFeed),
            PropertyValue.FromText(CarriageReturnLineFeed)
        };
    }

    /// <inheritdoc />
    public WriteResult Write(Place place, PropertyValue value)
    {
        if(place.Node == null || value.Type != PropertyValueType.Text)
            return WriteResult.Refused(RunReasons.NotFoundAgain());

        if(string.CompareOrdinal(value.Text, LineFeed) == 0)
            return WriteEndings(place.Node.SyntaxTree, "\n");

        if(string.CompareOrdinal(value.Text, CarriageReturnLineFeed) == 0)
            return WriteEndings(place.Node.SyntaxTree, "\r\n");

        return WriteResult.Refused(RunReasons.NotFoundAgain());
    }

    // The ending the file uses more comes first; a tie goes to the line feed.
    private static void AddBothByUse(string text, List<ReachableValue> values, ReachableValue lf, ReachableValue crlf)
    {
        var crlfCount = 0;
        var lfCount = 0;

        for(var i = 0; i < text.Length; i++)
        {
            if(text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                crlfCount++;
                i++;
            }
            else if(text[i] == '\n')
            {
                lfCount++;
            }
        }

        if(crlfCount > lfCount)
        {
            values.Add(crlf);
            values.Add(lf);
        }
        else
        {
            values.Add(lf);
            values.Add(crlf);
        }
    }

    private static WriteResult WriteEndings(SyntaxTree tree, string ending)
    {
        var root = tree.GetRoot();

        if(TokenSpansLines(root))
            return WriteResult.Refused(WriterReasons.StringSpansLines());

        if(CommentSpansLines(root))
            return WriteResult.Refused(WriterReasons.CommentSpansLines());

        var edits = new List<TextEdit>();
        var text = tree.GetText();

        foreach(var line in text.Lines)
        {
            AddEnding(edits, text, line, ending);
        }

        if(edits.Count == 0)
            return WriteResult.Refused(WriterReasons.AlreadyHasTheValue());

        return WriteResult.Written(edits, NoTokens, NoTokens, null);
    }

    // A line that ends with another ending changes; one right after the change before it joins it, so that they do not touch.
    private static void AddEnding(List<TextEdit> edits, SourceText text, TextLine line, string ending)
    {
        var length = line.EndIncludingLineBreak - line.End;

        if(length == 0 || string.CompareOrdinal(text.ToString(TextSpan.FromBounds(line.End, line.EndIncludingLineBreak)), ending) == 0)
            return;

        if(edits.Count > 0 && edits[edits.Count - 1].End == line.End)
        {
            var previous = edits[edits.Count - 1];

            edits[edits.Count - 1] = new TextEdit(previous.Start, previous.Length + length, previous.NewText + ending);

            return;
        }

        edits.Add(new TextEdit(line.End, length, ending));
    }

    private static bool TokenSpansLines(SyntaxNode root)
    {
        foreach(var token in root.DescendantTokens())
        {
            if(HoldsLineBreak(token.Text))
                return true;
        }

        return false;
    }

    private static bool CommentSpansLines(SyntaxNode root)
    {
        foreach(var trivia in root.DescendantTrivia())
        {
            if(IsComment(trivia) && HoldsLineBreak(trivia.ToString()))
                return true;
        }

        return false;
    }

    private static bool IsComment(SyntaxTrivia trivia)
    {
        return trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
            || trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
            || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);
    }

    // The five characters the reader counts as the end of a line.
    private static bool HoldsLineBreak(string text)
    {
        foreach(var character in text)
        {
            if(character == '\n' || character == '\r' || character == '\u0085' || character == '\u2028' || character == '\u2029')
                return true;
        }

        return false;
    }
}