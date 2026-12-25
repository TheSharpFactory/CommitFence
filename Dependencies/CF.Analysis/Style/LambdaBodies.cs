using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Style;

/// <summary>
/// Finds the lambdas whose body is not in the form asked for, IDE0053. The body is braces or the expression behind the
/// arrow, since a lambda has an arrow either way.
/// </summary>
/// <remarks>
/// The other form can turn an Action into a Func or choose another overload, so a lambda is only told when
/// <see cref="LambdaBinding" /> proves that nothing changes.
/// </remarks>
internal static class LambdaBodies
{
    /// <summary>
    /// Looks at one node. Lambdas inside it are not looked at: each is a node of its own.
    /// </summary>
    /// <param name="node">A node of the file; anything but a lambda is passed over.</param>
    /// <param name="context">What the file is checked for, with its model.</param>
    /// <param name="result">Where a lambda that is to change is added.</param>
    public static void Check(SyntaxNode node, BodyContext context, BodyResult result)
    {
        var option = context.Options.Lambdas;

        if(option == null || !(node is LambdaExpressionSyntax lambda))
            return;

        if(!BodyConversion.IsDue(lambda, lambda.Body, option.Choice, context.Project) || IsConditionalArm(lambda))
            return;

        var isKept = LambdaBinding.IsKept(context.Model, lambda);

        if(!isKept.HasValue)
        {
            result.RecordMissingBinding();
        }
        else if(isKept.Value)
        {
            result.Add(option, BodyConversion.MatchAt(lambda, lambda.Body, option));
        }
    }

    // the SDK leaves the lambdas of "a ? b : c" alone
    private static bool IsConditionalArm(LambdaExpressionSyntax lambda)
    {
        var parent = lambda.Parent;

        while(parent is ParenthesizedExpressionSyntax)
        {
            parent = parent.Parent;
        }

        return parent is ConditionalExpressionSyntax;
    }
}