using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// A statement that has a body, which may or may not be inside braces: an if or a loop, with the token the body follows.
/// </summary>
internal sealed class BracedBody
{
    private BracedBody(StatementSyntax owner, SyntaxToken headerEnd, StatementSyntax body)
    {
        Owner = owner;
        HeaderEnd = headerEnd;
        Body = body;
    }

    /// <summary>The statement that has the body.</summary>
    public StatementSyntax Owner { get; }

    /// <summary>The last token before the body: the closing parenthesis of the condition, or the do keyword.</summary>
    public SyntaxToken HeaderEnd { get; }

    /// <summary>The body: a block, or the one statement that stands without braces.</summary>
    public StatementSyntax Body { get; }

    /// <summary>The body of an if statement; nothing when the node is not one.</summary>
    /// <param name="node">The syntax node of the place.</param>
    public static BracedBody OfIf(SyntaxNode node)
    {
        if(node is IfStatementSyntax ifStatement)
            return new BracedBody(ifStatement, ifStatement.CloseParenToken, ifStatement.Statement);

        return null;
    }

    /// <summary>The body of a for, foreach, while or do statement; nothing when the node is none of them.</summary>
    /// <param name="node">The syntax node of the place.</param>
    public static BracedBody OfLoop(SyntaxNode node)
    {
        if(node is ForStatementSyntax forStatement)
            return new BracedBody(forStatement, forStatement.CloseParenToken, forStatement.Statement);

        if(node is CommonForEachStatementSyntax forEach)
            return new BracedBody(forEach, forEach.CloseParenToken, forEach.Statement);

        if(node is WhileStatementSyntax whileStatement)
            return new BracedBody(whileStatement, whileStatement.CloseParenToken, whileStatement.Statement);

        if(node is DoStatementSyntax doStatement)
            return new BracedBody(doStatement, doStatement.DoKeyword, doStatement.Statement);

        return null;
    }
}