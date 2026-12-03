using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Analysis.Fixing;

/// <summary>
/// Reads the syntax of a text the way the library reads code: the same language version and symbols, as a file or as a script.
/// </summary>
internal static class FixParsing
{
    private static readonly CSharpParseOptions _fileOptions = ProjectAnalysis.ParseOptionsOf(CodeAnalyzer.Symbols);
    private static readonly CSharpParseOptions _scriptOptions = _fileOptions.WithKind(SourceCodeKind.Script);

    /// <summary>The syntax tree of the text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="kind">Whether it is read as a file or as a script.</param>
    public static SyntaxTree Parse(string text, SourceCodeKind kind)
    {
        if(kind == SourceCodeKind.Script)
            return CSharpSyntaxTree.ParseText(text, _scriptOptions);

        return CSharpSyntaxTree.ParseText(text, _fileOptions);
    }

    /// <summary>The first syntax error of the tree, or nothing when it has none.</summary>
    /// <param name="tree">The tree.</param>
    public static Diagnostic FirstError(SyntaxTree tree)
    {
        foreach(var diagnostic in tree.GetDiagnostics())
        {
            if(diagnostic.Severity == DiagnosticSeverity.Error)
                return diagnostic;
        }

        return null;
    }

    /// <summary>The position of the first #if directive of the tree, or -1 when it has none.</summary>
    /// <param name="tree">The tree.</param>
    public static int FirstIfDirective(SyntaxTree tree)
    {
        foreach(var trivia in tree.GetRoot().DescendantTrivia())
        {
            if(trivia.IsKind(SyntaxKind.IfDirectiveTrivia))
                return trivia.SpanStart;
        }

        return -1;
    }

    /// <summary>The line and the column, each counted from 1, of a position of the tree.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="position">The position.</param>
    public static SourcePoint PointOf(SyntaxTree tree, int position)
    {
        var point = tree.GetText().Lines.GetLinePosition(position);

        return new SourcePoint(point.Line + 1, point.Character + 1);
    }
}