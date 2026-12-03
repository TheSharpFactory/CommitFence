using CF.Analysis.Catalog.Types;
using CF.CodeGeneration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// A constructor: read into a constructor of the model and written by the writer that declares a constructor.
/// </summary>
internal sealed class ConstructorDeclarationType : DeclarationType
{
    public ConstructorDeclarationType()
        : base(ConstructorType.Constructor, ArtifactKind.Constructor, "constructor", null)
    {
    }

    /// <inheritdoc />
    public override bool Accepts(SyntaxNode node)
    {
        return node is ConstructorDeclarationSyntax;
    }

    /// <inheritdoc />
    public override DeclarationRead Read(SyntaxNode node)
    {
        var syntax = (ConstructorDeclarationSyntax)node;
        var model = new ConstructorDeclaration
        {
            Name = syntax.Identifier.Text,
            Attributes = AttributeReading.Read(syntax.AttributeLists),
            Parameters = ParameterReading.Read(syntax.ParameterList)
        };

        var reason = ModifierReading.Read(syntax.Modifiers, model);

        if(reason != null)
            return DeclarationRead.Refused(reason);

        if(syntax.Initializer != null)
            model.BaseConstructor = CallOf(syntax.Initializer);

        return DeclarationRead.Of(model);
    }

    /// <inheritdoc />
    public override SyntaxToken LastHeadToken(SyntaxNode node)
    {
        var syntax = (ConstructorDeclarationSyntax)node;

        if(syntax.Body != null)
            return syntax.Body.OpenBraceToken.GetPreviousToken();

        if(syntax.ExpressionBody != null)
            return syntax.ExpressionBody.ArrowToken.GetPreviousToken();

        return syntax.SemicolonToken.GetPreviousToken();
    }

    /// <inheritdoc />
    public override CommentParts Comment(SyntaxNode node, DeclarationBase model)
    {
        var syntax = (ConstructorDeclarationSyntax)node;
        var declaration = (ConstructorDeclaration)model;

        declaration.Summary = CommentNames.EmptySummary();
        CommentNames.Use(declaration.Parameters, syntax.ParameterList);

        return ModelWriter.ConstructorComment(declaration);
    }

    /// <inheritdoc />
    public override string Write(DeclarationBase model)
    {
        return ModelWriter.Constructor((ConstructorDeclaration)model);
    }

    // The call after the colon: base or this, and its arguments.
    private static string CallOf(ConstructorInitializerSyntax initializer)
    {
        var call = TextSpan.FromBounds(initializer.ThisOrBaseKeyword.SpanStart, initializer.ArgumentList.Span.End);

        return SourceTexts.OfSpan(initializer, call);
    }
}