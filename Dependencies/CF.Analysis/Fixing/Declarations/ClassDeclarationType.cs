using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.CodeGeneration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// A class: read into a class of the model and written by the writer that opens a class.
/// </summary>
internal sealed class ClassDeclarationType : DeclarationType
{
    public ClassDeclarationType()
        : base(CSharpNames.Class, ArtifactKind.Class, "class", "{")
    {
    }

    /// <inheritdoc />
    public override bool Accepts(SyntaxNode node)
    {
        return node is ClassDeclarationSyntax;
    }

    /// <inheritdoc />
    public override DeclarationRead Read(SyntaxNode node)
    {
        var syntax = (ClassDeclarationSyntax)node;
        var model = new ClassDeclaration
        {
            Name = syntax.Identifier.Text,
            Attributes = AttributeReading.Read(syntax.AttributeLists)
        };

        var reason = ModifierReading.Read(syntax.Modifiers, model);

        if(reason == null)
            reason = GenericReading.Read(syntax.TypeParameterList, syntax.ConstraintClauses, model);

        if(reason == null && syntax.ParameterList != null)
            reason = DeclarationReasons.CannotWriteBack(SourceTexts.Of(syntax.ParameterList));

        if(reason != null)
            return DeclarationRead.Refused(reason);

        model.Interfaces = BaseTypesOf(syntax.BaseList);

        return DeclarationRead.Of(model);
    }

    /// <inheritdoc />
    public override SyntaxToken LastHeadToken(SyntaxNode node)
    {
        var syntax = (ClassDeclarationSyntax)node;

        if(syntax.OpenBraceToken.IsKind(SyntaxKind.None))
            return syntax.SemicolonToken.GetPreviousToken();

        return syntax.OpenBraceToken.GetPreviousToken();
    }

    /// <inheritdoc />
    public override CommentParts Comment(SyntaxNode node, DeclarationBase model)
    {
        var syntax = (ClassDeclarationSyntax)node;
        var declaration = (ClassDeclaration)model;

        declaration.Summary = CommentNames.EmptySummary();
        CommentNames.Use(declaration.GenericParams, syntax.TypeParameterList);

        return ModelWriter.ClassComment(declaration);
    }

    /// <inheritdoc />
    public override string Write(DeclarationBase model)
    {
        return ModelWriter.Class((ClassDeclaration)model);
    }

    // The code does not say which entry of the base list is the base class, so every entry is kept, in order, as an interface:
    // the writer writes them one after the other, as they stand.
    private static List<string> BaseTypesOf(BaseListSyntax baseList)
    {
        if(baseList == null || baseList.Types.Count == 0)
            return null;

        var types = new List<string>();

        foreach(var entry in baseList.Types)
        {
            types.Add(SourceTexts.Of(entry.Type));
        }

        return types;
    }
}