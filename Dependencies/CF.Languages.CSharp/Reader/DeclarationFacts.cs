using System.Collections.Generic;
using CF.Languages.CSharp.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

/// <summary>
/// Facts every declaration has in the same way: its modifiers, attributes and documentation comment.
/// </summary>
internal static class DeclarationFacts
{
    public static string KindOfType(SyntaxNode type)
    {
        if(type == null)
            return CSharpNames.None;

        switch(type.Kind())
        {
            case SyntaxKind.ClassDeclaration:
                return "class";
            case SyntaxKind.StructDeclaration:
                return "struct";
            case SyntaxKind.InterfaceDeclaration:
                return "interface";
            case SyntaxKind.RecordDeclaration:
            case SyntaxKind.RecordStructDeclaration:
                return "record";
            default:
                return CSharpNames.None;
        }
    }

    /// <summary>
    /// The type a member is declared in. A member of an extension block (<c>extension(string value) { ... }</c>)
    /// belongs to the static class around the block, not to the block.
    /// </summary>
    public static TypeDeclarationSyntax ContainingType(SyntaxNode node)
    {
        var parent = node.Parent;

        while(parent != null && parent.IsKind(SyntaxKind.ExtensionBlockDeclaration))
            parent = parent.Parent;

        return parent as TypeDeclarationSyntax;
    }

    public static string ModifierText(SyntaxTokenList modifiers)
    {
        var texts = new List<string>(modifiers.Count);

        foreach(var modifier in modifiers)
        {
            texts.Add(modifier.Text);
        }

        return string.Join(" ", texts);
    }

    public static bool IsOverride(SyntaxTokenList modifiers)
    {
        return modifiers.Any(SyntaxKind.OverrideKeyword);
    }

    public static string AttributeNames(SyntaxList<AttributeListSyntax> attributeLists)
    {
        var names = new List<string>();

        foreach(var list in attributeLists)
        {
            foreach(var attribute in list.Attributes)
            {
                names.Add(NameText(attribute.Name));
            }
        }

        return string.Join(", ", names);
    }

    /// <summary>
    /// A name as the compiler understands it: a name written with a leading at sign, or with unicode escapes, is the
    /// plain name. A qualified name keeps its dots.
    /// </summary>
    private static string NameText(NameSyntax name)
    {
        if(name is IdentifierNameSyntax identifier)
            return identifier.Identifier.ValueText;

        if(name is QualifiedNameSyntax qualified)
            return NameText(qualified.Left) + "." + NameText(qualified.Right);

        if(name is AliasQualifiedNameSyntax aliased)
            return aliased.Alias.Identifier.ValueText + "::" + NameText(aliased.Name);

        if(name is GenericNameSyntax generic)
            return generic.Identifier.ValueText + generic.TypeArgumentList;

        return name.ToString();
    }

    public static bool HasDocumentation(MemberDeclarationSyntax node)
    {
        return DocumentationComments(node).Count > 0;
    }

    /// <summary>
    /// The documentation comments of a declaration, in the order written. A comment counts where it sits above the first
    /// attribute and where it sits on the token right after the last attribute list, between the closing bracket and the
    /// first modifier or keyword.
    /// </summary>
    public static IReadOnlyList<SyntaxTrivia> DocumentationComments(MemberDeclarationSyntax node)
    {
        var comments = new List<SyntaxTrivia>();

        foreach(var trivia in node.GetLeadingTrivia())
        {
            if(IsDocumentationComment(trivia))
                comments.Add(trivia);
        }

        if(node.AttributeLists.Count > 0)
        {
            var afterAttributes = node.AttributeLists[node.AttributeLists.Count - 1].GetLastToken().GetNextToken();

            foreach(var trivia in afterAttributes.LeadingTrivia)
            {
                if(IsDocumentationComment(trivia))
                    comments.Add(trivia);
            }
        }

        return comments;
    }

    private static bool IsDocumentationComment(SyntaxTrivia trivia)
    {
        return trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia);
    }
}