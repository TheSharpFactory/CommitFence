using System;
using CF.Analysis.Reader;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Style;

/// <summary>
/// Tells from the syntax alone whether a body can change to the form a preference asks for, and which code the finding is
/// about.
/// </summary>
/// <remarks>
/// <para>
/// A body is told with its owner, the node that has the new form after the change: a method, constructor, operator,
/// conversion, local function, accessor or lambda with its own body, or a property or indexer with its own arrow. A
/// property or indexer that has accessors is given with the body of its getter, which stands for turning all the accessors
/// into one arrow. That the getter is alone and has nothing to lose is for the caller to know.
/// </para>
/// <para>
/// The body is the <see cref="BlockSyntax" />, the <see cref="ArrowExpressionClauseSyntax" />, or for a lambda its
/// <see cref="AnonymousFunctionExpressionSyntax.Body" />.
/// </para>
/// </remarks>
internal static class BodyConversion
{
    private static Version FirstWithArrowMembers { get; } = new Version(6, 0);

    // also the first with throw expressions
    private static Version FirstWithArrowsEverywhere { get; } = new Version(7, 0);

    /// <summary>
    /// Whether a body is not in the form asked for and can take it. Braces are always allowed. An arrow needs a body that is
    /// one expression and a project known to compile as a C# that has it, since every file is parsed as the newest C#.
    /// </summary>
    /// <param name="owner">The node that would have the new form.</param>
    /// <param name="body">Its body, or the body of its getter; null when there is none.</param>
    /// <param name="form">The form asked for: one of the three for bodies.</param>
    /// <param name="project">The file's own project; null when none is known.</param>
    /// <returns>True when the body is to change.</returns>
    public static bool IsDue(SyntaxNode owner, SyntaxNode body, StylePreference form, ProjectContext project)
    {
        // no body, or code that is still being written
        if(body == null || owner.GetLastToken(includeZeroWidth: true).IsMissing)
            return false;

        var canChange = form == StylePreference.BlockBody
            ? CanBecomeBlock(owner, body)
            : CanBecomeArrow(owner, body, form, project);

        return canChange && !HasConditionalCode(owner, ReachOf(owner, body));
    }

    /// <summary>
    /// The place of a body that <see cref="IsDue" />. The location is the one the SDK marks; the reach is the code the
    /// change replaces, whatever is marked.
    /// </summary>
    /// <param name="owner">The node that would have the new form.</param>
    /// <param name="body">Its body, or the body of its getter.</param>
    /// <param name="option">The check that asks for the change.</param>
    /// <returns>The place.</returns>
    public static StyleMatch MatchAt(SyntaxNode owner, SyntaxNode body, StyleOption option)
    {
        var lines = new SourceLines(owner.SyntaxTree);

        return new StyleMatch(
            lines.SpanBetween(LocationOf(owner, body, option.HasVisibleSuffix)),
            lines.SpanBetween(ReachOf(owner, body)));
    }

    private static bool CanBecomeBlock(SyntaxNode owner, SyntaxNode body)
    {
        if(body is BlockSyntax || AccessorsOf(owner) != null)
            return false;

        var expression = body is ArrowExpressionClauseSyntax arrow ? arrow.Expression : body;

        return !expression.IsMissing;
    }

    private static bool CanBecomeArrow(SyntaxNode owner, SyntaxNode body, StylePreference form, ProjectContext project)
    {
        // an arrow already, unless it is the one of a getter
        if(!(body is BlockSyntax) && AccessorsOf(owner) == null)
            return false;

        var expression = OnlyExpressionOf(body);

        if(expression == null || expression.IsMissing || !IsArrowKnown(owner, expression, project))
            return false;

        return form != StylePreference.SingleLineExpressionBody || FitsOnOneLine(expression);
    }

    private static AccessorListSyntax AccessorsOf(SyntaxNode owner)
    {
        return owner is BasePropertyDeclarationSyntax property ? property.AccessorList : null;
    }

    /// <summary>
    /// The expression that is all a body does, or null. A bare return, a rethrow and an iterator's yield have none.
    /// </summary>
    private static ExpressionSyntax OnlyExpressionOf(SyntaxNode body)
    {
        if(body is ArrowExpressionClauseSyntax arrow)
            return arrow.Expression;

        if(!(body is BlockSyntax block) || block.Statements.Count != 1)
            return null;

        var statement = block.Statements[0];

        if(statement is ReturnStatementSyntax returned)
            return returned.Expression;

        if(statement is ThrowStatementSyntax thrown)
            return thrown.Expression;

        if(statement is ExpressionStatementSyntax alone)
            return alone.Expression;

        return null;
    }

    private static bool IsArrowKnown(SyntaxNode owner, ExpressionSyntax expression, ProjectContext project)
    {
        var isThrow = expression is ThrowExpressionSyntax || expression.Parent is ThrowStatementSyntax;

        if(owner is LambdaExpressionSyntax && !isThrow)
            return true;

        if(project == null || project.LanguageVersion == null)
            return false;

        var needsLater = isThrow || owner is ConstructorDeclarationSyntax || owner is AccessorDeclarationSyntax || owner is LocalFunctionStatementSyntax;

        return project.LanguageVersion >= (needsLater ? FirstWithArrowsEverywhere : FirstWithArrowMembers);
    }

    // the expression as it would follow the arrow: "throw" stays with it, "return" does not
    private static bool FitsOnOneLine(ExpressionSyntax expression)
    {
        var first = expression.Parent is ThrowStatementSyntax thrown ? thrown.ThrowKeyword : expression.GetFirstToken();

        return new SourceLines(expression.SyntaxTree).TokensFitOnOneLine(first, expression.GetLastToken());
    }

    private static TextSpan LocationOf(SyntaxNode owner, SyntaxNode body, bool hasVisibleSuffix)
    {
        if(owner is LambdaExpressionSyntax lambda)
            return TextSpan.FromBounds(lambda.SpanStart, lambda.ArrowToken.Span.End);

        if(!hasVisibleSuffix)
            return owner.Span;

        return body is BlockSyntax block ? block.Statements[0].Span : body.Span;
    }

    private static TextSpan ReachOf(SyntaxNode owner, SyntaxNode body)
    {
        if(owner is LambdaExpressionSyntax lambda)
            return TextSpan.FromBounds(lambda.ArrowToken.SpanStart, body.Span.End);

        var accessors = AccessorsOf(owner);

        if(accessors != null)
            return accessors.Span;

        // an arrow's owner ends in its semicolon
        return body is BlockSyntax ? body.Span : TextSpan.FromBounds(body.SpanStart, owner.Span.End);
    }

    // only one branch of an #if is in the tree, so the change would lose the others
    private static bool HasConditionalCode(SyntaxNode owner, TextSpan reach)
    {
        if(!owner.ContainsDirectives)
            return false;

        foreach(var trivia in owner.DescendantTrivia(reach))
        {
            if(reach.Contains(trivia.SpanStart) && IsConditional(trivia))
                return true;
        }

        return false;
    }

    private static bool IsConditional(SyntaxTrivia trivia)
    {
        return trivia.IsKind(SyntaxKind.IfDirectiveTrivia)
            || trivia.IsKind(SyntaxKind.ElifDirectiveTrivia)
            || trivia.IsKind(SyntaxKind.ElseDirectiveTrivia)
            || trivia.IsKind(SyntaxKind.EndIfDirectiveTrivia);
    }
}