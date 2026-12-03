using CF.Analysis.Catalog;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing;

/// <summary>
/// One text read as a review reads it: its syntax tree and the artifacts the walker made of it.
/// </summary>
internal sealed class FixWalk
{
    private readonly SourceText _source;

    public FixWalk(string text, SyntaxTree tree, WalkedFile walked, SemanticModel model)
    {
        Text = text;
        Tree = tree;
        Walked = walked;
        Model = model;
        _source = tree.GetText();
    }

    /// <summary>The text.</summary>
    public string Text { get; }

    /// <summary>The syntax tree of the text.</summary>
    public SyntaxTree Tree { get; }

    /// <summary>What the walker made of the text.</summary>
    public WalkedFile Walked { get; }

    /// <summary>What the compiler says of the text, asked only what a name binds to.</summary>
    public SemanticModel Model { get; }

    /// <summary>The position of a line and a column, each counted from 1.</summary>
    public int OffsetOf(int line, int column)
    {
        var index = line - 1;

        if(index < 0)
            return 0;

        if(index >= _source.Lines.Count)
            return Text.Length;

        return _source.Lines[index].Start + column - 1;
    }

    /// <summary>The line, counted from 1, of a position.</summary>
    public int LineOf(int position)
    {
        return _source.Lines.GetLinePosition(position).Line + 1;
    }

    /// <summary>The column, counted from 1, of a position.</summary>
    public int ColumnOf(int position)
    {
        return _source.Lines.GetLinePosition(position).Character + 1;
    }

    /// <summary>Where an artifact starts.</summary>
    public int StartOf(Artifact artifact)
    {
        return OffsetOf(artifact.Span.StartLine, artifact.Span.StartColumn);
    }

    /// <summary>Where an artifact ends.</summary>
    public int EndOf(Artifact artifact)
    {
        return OffsetOf(artifact.Span.EndLine, artifact.Span.EndColumn);
    }

    /// <summary>
    /// The syntax node an artifact was made from, found again from the artifact's span: the innermost node that has exactly
    /// that span. The artifact of the file is the compilation unit itself: its span holds the trivia at both ends of the text,
    /// which the node's own span leaves out, so no span is compared for it. Nothing when no node has the span.
    /// </summary>
    /// <param name="artifact">The artifact.</param>
    public SyntaxNode FindNode(Artifact artifact)
    {
        if(string.CompareOrdinal(artifact.Type, CSharpNames.File) == 0)
            return Tree.GetRoot();

        if(string.CompareOrdinal(artifact.Type, CSharpNames.Usage) == 0)
            return FindUse(artifact);

        var start = StartOf(artifact);
        var end = EndOf(artifact);
        var root = Tree.GetRoot();

        if(end < start || end > root.FullSpan.End)
            return null;

        var span = TextSpan.FromBounds(start, end);
        var node = root.FindNode(span, false, true);

        if(node.Span != span)
            return null;

        return node;
    }

    // A usage keeps only the position where its name starts: the node is the one the token that starts there belongs to.
    private SyntaxNode FindUse(Artifact artifact)
    {
        var start = StartOf(artifact);
        var root = Tree.GetRoot();

        if(start < 0 || start >= root.FullSpan.End)
            return null;

        var token = root.FindToken(start);

        if(token.SpanStart != start)
            return null;

        return token.Parent;
    }
}