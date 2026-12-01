using CF.Analysis.Catalog;
using CF.CodeGeneration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// A method: read into a method of the model and written by the writer that declares a method.
/// </summary>
internal sealed class MethodDeclarationType : DeclarationType
{
    public MethodDeclarationType()
        : base(CSharpNames.Method, ArtifactKind.Method, "method", ";")
    {
    }

    /// <inheritdoc />
    public override bool Accepts(SyntaxNode node)
    {
        return node is MethodDeclarationSyntax;
    }

    /// <inheritdoc />
    public override DeclarationRead Read(SyntaxNode node)
    {
        var syntax = (MethodDeclarationSyntax)node;
        var model = new MethodDeclaration
        {
            Name = syntax.Identifier.Text,
            Attributes = AttributeReading.Read(syntax.AttributeLists),
            Parameters = ParameterReading.Read(syntax.ParameterList)
        };

        var reason = ModifierReading.Read(syntax.Modifiers, model);

        if(reason == null)
            reason = TypeReading.Reason(syntax.ReturnType);

        if(reason == null && syntax.ExplicitInterfaceSpecifier != null)
            reason = DeclarationReasons.CannotWriteBack(SourceTexts.Of(syntax.ExplicitInterfaceSpecifier));

        if(reason == null)
            reason = GenericReading.Read(syntax.TypeParameterList, syntax.ConstraintClauses, model);

        if(reason != null)
            return DeclarationRead.Refused(reason);

        model.ReturnType = model.IsAsync ? TypeReading.OfAsync(syntax.ReturnType) : TypeReading.Of(syntax.ReturnType);

        return DeclarationRead.Of(model);
    }

    /// <inheritdoc />
    public override SyntaxToken LastHeadToken(SyntaxNode node)
    {
        var syntax = (MethodDeclarationSyntax)node;

        if(syntax.Body != null)
            return syntax.Body.OpenBraceToken.GetPreviousToken();

        if(syntax.ExpressionBody != null)
            return syntax.ExpressionBody.ArrowToken.GetPreviousToken();

        return syntax.SemicolonToken.GetPreviousToken();
    }

    /// <inheritdoc />
    public override CommentParts Comment(SyntaxNode node, DeclarationBase model)
    {
        var syntax = (MethodDeclarationSyntax)node;
        var declaration = (MethodDeclaration)model;

        declaration.Summary = CommentNames.EmptySummary();
        CommentNames.Use(declaration.Parameters, syntax.ParameterList);
        CommentNames.Use(declaration.GenericParams, syntax.TypeParameterList);
        declaration.ReturnType = TypeReading.OneLine(ReturnsRule.For(declaration.ReturnType, syntax.ReturnType));

        return ModelWriter.MethodComment(declaration);
    }

    /// <inheritdoc />
    public override string CommentReason(SyntaxNode node)
    {
        return TypeReading.CommentReason(((MethodDeclarationSyntax)node).ReturnType);
    }

    /// <inheritdoc />
    public override string Write(DeclarationBase model)
    {
        return ModelWriter.Method((MethodDeclaration)model);
    }
}