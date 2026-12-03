using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// A statement that has a body, which may or may not be inside braces: an if or a loop, with the token the body follows.
/// </summary>
internal sealed class BracedBody
{
    private BracedBody(StatementSyntax owner, SyntaxToken headerEnd, StatementSyntax body, bool isElse)
    {
        Owner = owner;
        HeaderEnd = headerEnd;
        Body = body;
        IsElse = isElse;
    }

    /// <summary>The statement that has the body.</summary>
    public StatementSyntax Owner { get; }

    /// <summary>The last token before the body: the closing parenthesis of the condition, or the do keyword.</summary>
    public SyntaxToken HeaderEnd { get; }

    /// <summary>The body: a block, or the one statement that stands without braces.</summary>
    public StatementSyntax Body { get; }

    /// <summary>True when the body is the one of the else of the owner, which is an if statement.</summary>
    public bool IsElse { get; }

    /// <summary>The first token of the line the body hangs from: the one that sets the indentation of its braces.</summary>
    public SyntaxToken Anchor
    {
        get
        {
            return IsElse ? HeaderEnd : Owner.GetFirstToken();
        }
    }

    /// <summary>The body of an if statement; nothing when the node is not one.</summary>
    /// <param name="node">The syntax node of the place.</param>
    public static BracedBody OfIf(SyntaxNode node)
    {
        if(node is IfStatementSyntax ifStatement)
            return new BracedBody(ifStatement, ifStatement.CloseParenToken, ifStatement.Statement, false);

        return null;
    }

    /// <summary>
    /// The body of the last else of an if statement: the else that holds a block or one statement. Nothing when the node is
    /// not an if statement, or its else holds an if statement, or it has no else.
    /// </summary>
    /// <param name="node">The syntax node of the place.</param>
    public static BracedBody OfElse(SyntaxNode node)
    {
        if(node is IfStatementSyntax ifStatement && ifStatement.Else != null && !(ifStatement.Else.Statement is IfStatementSyntax))
            return new BracedBody(ifStatement, ifStatement.Else.ElseKeyword, ifStatement.Else.Statement, true);

        return null;
    }

    /// <summary>The body of a for, foreach, while or do statement; nothing when the node is none of them.</summary>
    /// <param name="node">The syntax node of the place.</param>
    public static BracedBody OfLoop(SyntaxNode node)
    {
        if(node is ForStatementSyntax forStatement)
            return new BracedBody(forStatement, forStatement.CloseParenToken, forStatement.Statement, false);

        if(node is CommonForEachStatementSyntax forEach)
            return new BracedBody(forEach, forEach.CloseParenToken, forEach.Statement, false);

        if(node is WhileStatementSyntax whileStatement)
            return new BracedBody(whileStatement, whileStatement.CloseParenToken, whileStatement.Statement, false);

        if(node is DoStatementSyntax doStatement)
            return new BracedBody(doStatement, doStatement.DoKeyword, doStatement.Statement, false);

        return null;
    }
}