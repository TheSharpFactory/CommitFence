using CF.Analysis.Catalog.Types;
using CF.CodeGeneration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// A field: read into a field of the model and written by the writer that writes a field, whole with its semicolon.
/// </summary>
internal sealed class FieldDeclarationType : DeclarationType
{
    public FieldDeclarationType()
        : base(FieldType.Field, ArtifactKind.Field, "field", null)
    {
    }

    /// <inheritdoc />
    public override bool Accepts(SyntaxNode node)
    {
        return node is FieldDeclarationSyntax;
    }

    /// <inheritdoc />
    public override DeclarationRead Read(SyntaxNode node)
    {
        var syntax = (FieldDeclarationSyntax)node;
        var variables = syntax.Declaration.Variables;
        var model = new FieldDeclaration
        {
            Name = variables[0].Identifier.Text,
            Attributes = AttributeReading.Read(syntax.AttributeLists)
        };

        var reason = ModifierReading.Read(syntax.Modifiers, model);

        if(reason == null)
            reason = TypeReading.Reason(syntax.Declaration.Type);

        if(reason == null && variables.Count > 1)
            reason = DeclarationReasons.CannotWriteBack(SecondVariableOf(syntax.Declaration));

        if(reason != null)
            return DeclarationRead.Refused(reason);

        model.ReturnType = TypeReading.Of(syntax.Declaration.Type);

        if(variables[0].Initializer != null)
            model.DefaultValue = SourceTexts.Of(variables[0].Initializer.Value);

        return DeclarationRead.Of(model);
    }

    /// <inheritdoc />
    public override SyntaxToken LastHeadToken(SyntaxNode node)
    {
        return ((FieldDeclarationSyntax)node).SemicolonToken;
    }

    /// <inheritdoc />
    public override CommentParts Comment(SyntaxNode node, DeclarationBase model)
    {
        var declaration = (FieldDeclaration)model;

        declaration.Summary = CommentNames.EmptySummary();

        return ModelWriter.FieldComment(declaration);
    }

    /// <inheritdoc />
    public override string Write(DeclarationBase model)
    {
        return ModelWriter.Field((FieldDeclaration)model);
    }

    // The comma and the second variable: the first thing of the declaration the model has no member for.
    private static string SecondVariableOf(VariableDeclarationSyntax declaration)
    {
        var span = TextSpan.FromBounds(declaration.Variables.GetSeparator(0).SpanStart, declaration.Variables[1].Span.End);

        return SourceTexts.OfSpan(declaration, span);
    }
}