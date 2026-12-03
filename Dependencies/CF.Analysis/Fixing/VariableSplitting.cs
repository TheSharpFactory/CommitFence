using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing;

/// <summary>
/// Splits a declaration of several variables, in a field or in a local declaration, into one declaration for each variable:
/// each on its own line with the indentation of the first, and each with everything the original has before its first
/// variable, such as the attributes, the modifiers and the type, written again.
/// </summary>
internal sealed class VariableSplitting
{
    private readonly SyntaxNode _owner;
    private readonly VariableDeclarationSyntax _declaration;
    private readonly FileLayout _layout;
    private readonly SourceText _text;

    public VariableSplitting(SyntaxNode owner, VariableDeclarationSyntax declaration)
    {
        _owner = owner;
        _declaration = declaration;
        _layout = new FileLayout(owner.SyntaxTree);
        _text = owner.SyntaxTree.GetText();
    }

    /// <summary>Writes the split: the changes, with the tokens it adds and removes; or the reason the declaration stays.</summary>
    public WriteResult Write()
    {
        var first = _owner.GetFirstToken();

        if(!_layout.IsBlank(_layout.LineOf(first.SpanStart).Start, first.SpanStart))
            return WriteResult.Refused(WriterReasons.DeclarationDoesNotStartItsLine());

        var firstVariable = _declaration.Variables[0].GetFirstToken();
        var start = TokensBetween(first, firstVariable);

        if(!OnlyWhiteSpace(start, first) || !IsBlankTrivia(firstVariable.LeadingTrivia))
            return WriteResult.Refused(WriterReasons.CommentInDeclarationStart());

        if(!OnlyWhiteSpaceBetweenVariables())
            return WriteResult.Refused(WriterReasons.CommentBetweenVariables());

        var prefix = _text.ToString(TextSpan.FromBounds(first.SpanStart, firstVariable.SpanStart));
        var indent = _layout.IndentOf(first.SpanStart);
        var edits = new List<TextEdit>();

        for(var i = 0; i < _declaration.Variables.Count - 1; i++)
        {
            var from = _declaration.Variables[i].Span.End;
            var to = _declaration.Variables[i + 1].SpanStart;

            edits.Add(new TextEdit(from, to - from, ";" + _layout.EndingAfter(from) + indent + prefix));
        }

        var added = AddedTokens(start);
        var removed = RemovedTokens();

        Cancel(added, removed);

        return WriteResult.Written(edits, added, removed, null);
    }

    // The tokens from the first one of the declaration up to the first variable, not including it.
    private static List<SyntaxToken> TokensBetween(SyntaxToken first, SyntaxToken stop)
    {
        var tokens = new List<SyntaxToken>();

        for(var token = first; token != stop; token = token.GetNextToken())
        {
            tokens.Add(token);
        }

        return tokens;
    }

    // Only white space and line ends are around the tokens, but for what stands before the first of them.
    private static bool OnlyWhiteSpace(List<SyntaxToken> tokens, SyntaxToken first)
    {
        foreach(var token in tokens)
        {
            if(token != first && !IsBlankTrivia(token.LeadingTrivia))
                return false;

            if(!IsBlankTrivia(token.TrailingTrivia))
                return false;
        }

        return true;
    }

    private bool OnlyWhiteSpaceBetweenVariables()
    {
        var variables = _declaration.Variables;

        for(var i = 0; i < variables.Count - 1; i++)
        {
            var comma = variables.GetSeparator(i);

            if(!IsBlankTrivia(variables[i].GetLastToken().TrailingTrivia) || !IsBlankTrivia(comma.LeadingTrivia))
                return false;

            if(!IsBlankTrivia(comma.TrailingTrivia) || !IsBlankTrivia(variables[i + 1].GetFirstToken().LeadingTrivia))
                return false;
        }

        return true;
    }

    private static bool IsBlankTrivia(SyntaxTriviaList trivia)
    {
        foreach(var piece in trivia)
        {
            if(!piece.IsKind(SyntaxKind.WhitespaceTrivia) && !piece.IsKind(SyntaxKind.EndOfLineTrivia))
                return false;
        }

        return true;
    }

    // Each new declaration ends with a semicolon and begins with the tokens before the first variable, written again.
    private List<string> AddedTokens(List<SyntaxToken> repeated)
    {
        var added = new List<string>();

        for(var i = 0; i < _declaration.Variables.Count - 1; i++)
        {
            added.Add(";");

            foreach(var token in repeated)
            {
                added.Add(token.Text);
            }
        }

        return added;
    }

    // Each separator that goes is a comma.
    private List<string> RemovedTokens()
    {
        var removed = new List<string>();

        for(var i = 0; i < _declaration.Variables.Count - 1; i++)
        {
            removed.Add(",");
        }

        return removed;
    }

    // A token both added and removed is neither: the proof then reads the one in place as the one that stays.
    private static void Cancel(List<string> added, List<string> removed)
    {
        for(var i = removed.Count - 1; i >= 0; i--)
        {
            var found = added.IndexOf(removed[i]);

            if(found < 0)
                continue;

            added.RemoveAt(found);
            removed.RemoveAt(i);
        }
    }
}