using CF.Analysis.Catalog.Types;
using CF.CodeGeneration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// A property: read into a property of the model and written by the writer that opens a property. An indexer is not one.
/// </summary>
internal sealed class PropertyDeclarationType : DeclarationType
{
    public PropertyDeclarationType()
        : base(PropertyType.Name, ArtifactKind.Property, "property", "{")
    {
    }

    /// <inheritdoc />
    public override bool Accepts(SyntaxNode node)
    {
        return node is PropertyDeclarationSyntax;
    }

    /// <inheritdoc />
    public override DeclarationRead Read(SyntaxNode node)
    {
        var syntax = (PropertyDeclarationSyntax)node;
        var model = new PropertyDeclaration
        {
            Name = syntax.Identifier.Text,
            Attributes = AttributeReading.Read(syntax.AttributeLists)
        };

        var reason = ModifierReading.Read(syntax.Modifiers, model);

        if(reason == null)
            reason = TypeReading.Reason(syntax.Type);

        if(reason == null && syntax.ExplicitInterfaceSpecifier != null)
            reason = DeclarationReasons.CannotWriteBack(SourceTexts.Of(syntax.ExplicitInterfaceSpecifier));

        if(reason != null)
            return DeclarationRead.Refused(reason);

        model.ReturnType = TypeReading.Of(syntax.Type);

        return DeclarationRead.Of(model);
    }

    /// <inheritdoc />
    public override SyntaxToken LastHeadToken(SyntaxNode node)
    {
        var syntax = (PropertyDeclarationSyntax)node;

        if(syntax.AccessorList != null)
            return syntax.AccessorList.OpenBraceToken.GetPreviousToken();

        if(syntax.ExpressionBody != null)
            return syntax.ExpressionBody.ArrowToken.GetPreviousToken();

        return syntax.SemicolonToken.GetPreviousToken();
    }

    /// <inheritdoc />
    public override CommentParts Comment(SyntaxNode node, DeclarationBase model)
    {
        var declaration = (PropertyDeclaration)model;

        declaration.Summary = CommentNames.EmptySummary();
        declaration.ReturnType = TypeReading.OneLine(declaration.ReturnType);

        return ModelWriter.PropertyComment(declaration);
    }

    /// <inheritdoc />
    public override string CommentReason(SyntaxNode node)
    {
        return TypeReading.CommentReason(((PropertyDeclarationSyntax)node).Type);
    }

    /// <inheritdoc />
    public override string Write(DeclarationBase model)
    {
        return ModelWriter.Property((PropertyDeclaration)model);
    }
}