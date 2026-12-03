using System.Collections.Generic;
using System.Linq;
using CF.Analysis.Catalog;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Reader;

/// <summary>
/// The properties of a property or indexer declaration.
/// </summary>
internal static class PropertyDeclarationProperties
{
    private static string IndexerName { get; } = "this";

    /// <summary>Reads the properties of one property declaration.</summary>
    public static IReadOnlyList<Property> Create(PropertyDeclarationSyntax node, SourceLines lines)
    {
        return CreateForMember(node, node.Identifier.ValueText, lines);
    }

    /// <summary>Reads the properties of one indexer declaration.</summary>
    public static IReadOnlyList<Property> Create(IndexerDeclarationSyntax node, SourceLines lines)
    {
        return CreateForMember(node, IndexerName, lines);
    }

    private static IReadOnlyList<Property> CreateForMember(BasePropertyDeclarationSyntax node, string name, SourceLines lines)
    {
        var containingType = DeclarationFacts.ContainingType(node);
        var writtenAccess = AccessRules.WrittenAccess(node.Modifiers);
        var setter = FindSetterAccessor(node.AccessorList);
        var hasInit = setter != null && setter.IsKind(SyntaxKind.InitAccessorDeclaration);

        return new PropertyList()
            .Syntax(CSharpNames.Name, name)
            .Syntax(CSharpNames.WrittenAccess, writtenAccess)
            .Syntax(CSharpNames.Modifiers, DeclarationFacts.ModifierText(node.Modifiers))
            .Syntax(PropertyType.IsStatic, node.Modifiers.Any(SyntaxKind.StaticKeyword))
            .Syntax(CSharpNames.IsOverride, DeclarationFacts.IsOverride(node.Modifiers))
            .Syntax(CSharpNames.IsExplicitInterfaceImplementation, node.ExplicitInterfaceSpecifier != null)
            .Syntax(CSharpNames.ContainingType, DeclarationFacts.KindOfType(containingType))
            .Syntax(CSharpNames.ContainingTypeWrittenAccess, ContainingTypeWrittenAccess(containingType))
            .Syntax(CSharpNames.DocumentationPresent, DeclarationFacts.HasDocumentation(node))
            .Syntax(PropertyType.SetterAccess, ResolveSetterAccess(setter, writtenAccess, containingType))
            .Syntax(PropertyType.HasInit, hasInit)
            .Syntax(CSharpNames.Lines, lines.LineCount(node))
            .ToList();
    }

    private static string ContainingTypeWrittenAccess(TypeDeclarationSyntax containingType)
    {
        if(containingType == null)
            return CSharpNames.None;

        return AccessRules.WrittenAccess(containingType.Modifiers);
    }

    private static AccessorDeclarationSyntax FindSetterAccessor(AccessorListSyntax accessorList)
    {
        if(accessorList == null)
            return null;

        for(var i = 0; i < accessorList.Accessors.Count; i++)
        {
            var accessor = accessorList.Accessors[i];

            if(accessor.IsKind(SyntaxKind.SetAccessorDeclaration) || accessor.IsKind(SyntaxKind.InitAccessorDeclaration))
                return accessor;
        }

        return null;
    }

    private static string ResolveSetterAccess(AccessorDeclarationSyntax setter, string propertyAccess, TypeDeclarationSyntax containingType)
    {
        if(setter == null)
            return CSharpNames.None;

        var accessorAccess = AccessRules.WrittenAccess(setter.Modifiers);

        if(string.CompareOrdinal(accessorAccess, CSharpNames.None) != 0)
            return accessorAccess;

        if(string.CompareOrdinal(propertyAccess, CSharpNames.None) != 0)
            return propertyAccess;

        if(containingType is InterfaceDeclarationSyntax)
            return "public";

        return "private";
    }
}