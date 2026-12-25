using CF.Core.Rules;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Style;

/// <summary>
/// Runs the checks of bodies, IDE0021 to IDE0027, IDE0053 and IDE0061, over one source file in a single pass.
/// </summary>
internal static class BodyChecks
{
    /// <summary>
    /// Finds the bodies that are not in the form asked for. With every check off the file is not looked at.
    /// </summary>
    /// <param name="model">The model the file's analysis already has; only the check of lambdas asks it anything.</param>
    /// <param name="options">The checks as they hold for the file.</param>
    /// <param name="project">The file's own project; null when none is known.</param>
    /// <returns>The places of each check, in the order of the file.</returns>
    public static BodyResult Find(SemanticModel model, BodyOptions options, ProjectContext project)
    {
        var result = new BodyResult();

        if(options.AreAllOff)
            return result;

        var context = new BodyContext(options, project, model);
        var root = model.SyntaxTree.GetRoot();

        // only local functions and lambdas are written inside other code
        var nodes = options.LocalFunctions != null || options.Lambdas != null
            ? root.DescendantNodes()
            : root.DescendantNodes(HoldsMembers);

        foreach(var node in nodes)
        {
            CheckNode(node, context, result);
        }

        return result;
    }

    private static void CheckNode(SyntaxNode node, BodyContext context, BodyResult result)
    {
        if(node is BasePropertyDeclarationSyntax)
        {
            // brings its accessors along
            PropertyBodies.Check(node, context, result);
        }
        else if(node is LambdaExpressionSyntax)
        {
            LambdaBodies.Check(node, context, result);
        }
        else if(node is BaseMethodDeclarationSyntax || node is LocalFunctionStatementSyntax)
        {
            DeclarationBodies.Check(node, context, result);
        }
    }

    private static bool HoldsMembers(SyntaxNode node)
    {
        return !(node is StatementSyntax) && !(node is ExpressionSyntax);
    }
}