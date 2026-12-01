using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Tells when taking the braces off a body would give an else to another if: an else belongs to the nearest if before it that
/// has none.
/// </summary>
internal static class ElseOwnership
{
    /// <summary>
    /// Whether the statement is or ends in an if that has no else, looking down the statement that ends it.
    /// </summary>
    /// <param name="statement">The statement.</param>
    public static bool EndsInIfWithoutElse(StatementSyntax statement)
    {
        var current = statement;

        while(current != null)
        {
            if(current is IfStatementSyntax ifStatement)
            {
                if(ifStatement.Else == null)
                    return true;

                current = ifStatement.Else.Statement;
            }
            else
            {
                current = EmbeddedOf(current);
            }
        }

        return false;
    }

    /// <summary>
    /// Whether an else comes right after the statement, or right after a statement that ends with it: the else of its own if,
    /// or of an if around it that it ends.
    /// </summary>
    /// <param name="owner">The if or loop whose body loses its braces.</param>
    public static bool ElseFollows(StatementSyntax owner)
    {
        if(owner is DoStatementSyntax)
            return false;

        if(owner is IfStatementSyntax ownIf && ownIf.Else != null)
            return true;

        return ElseFollowsAfter(owner);
    }

    /// <summary>
    /// Whether an else comes right after the statement and what it ends, not counting an else of the statement itself: the
    /// else of an if around it that it ends.
    /// </summary>
    /// <param name="owner">The statement.</param>
    public static bool ElseFollowsAfter(StatementSyntax owner)
    {
        if(owner is DoStatementSyntax)
            return false;

        var node = (SyntaxNode)owner;

        for(var parent = node.Parent; parent != null; parent = node.Parent)
        {
            if(parent is ElseClauseSyntax)
            {
                node = parent.Parent;
            }
            else if(parent is IfStatementSyntax ifParent && ifParent.Statement == node)
            {
                if(ifParent.Else != null)
                    return true;

                node = parent;
            }
            else if(EmbeddedOf(parent) == node)
            {
                node = parent;
            }
            else
            {
                return false;
            }
        }

        return false;
    }

    // The statement a loop, a lock, a using, a fixed or a label ends with.
    private static StatementSyntax EmbeddedOf(SyntaxNode node)
    {
        if(node is WhileStatementSyntax whileStatement)
            return whileStatement.Statement;

        if(node is ForStatementSyntax forStatement)
            return forStatement.Statement;

        if(node is CommonForEachStatementSyntax forEach)
            return forEach.Statement;

        if(node is LockStatementSyntax lockStatement)
            return lockStatement.Statement;

        if(node is UsingStatementSyntax usingStatement)
            return usingStatement.Statement;

        if(node is FixedStatementSyntax fixedStatement)
            return fixedStatement.Statement;

        if(node is LabeledStatementSyntax labeled)
            return labeled.Statement;

        return null;
    }
}