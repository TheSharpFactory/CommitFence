using System.Collections.Generic;
using System.Linq;
using CF.Core.Code;
using CF.Languages.CSharp.Catalog;
using CF.Languages.CSharp.Catalog.Types;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

/// <summary>
/// The properties of a field declaration.
/// </summary>
internal static class FieldProperties
{
    /// <summary>Reads the properties of one field declaration.</summary>
    public static IReadOnlyList<Property> Create(FieldDeclarationSyntax node)
    {
        var containingType = DeclarationFacts.ContainingType(node);
        var variables = node.Declaration.Variables;
        var firstName = variables.Count > 0 ? variables[0].Identifier.ValueText : string.Empty;

        return new PropertyList()
            .Syntax(CSharpNames.Name, firstName)
            .Syntax(CSharpNames.WrittenAccess, AccessRules.WrittenAccess(node.Modifiers))
            .Syntax(CSharpNames.Modifiers, DeclarationFacts.ModifierText(node.Modifiers))
            .Syntax(FieldType.IsConst, node.Modifiers.Any(SyntaxKind.ConstKeyword))
            .Syntax(FieldType.IsStatic, node.Modifiers.Any(SyntaxKind.StaticKeyword))
            .Syntax(FieldType.IsReadonly, node.Modifiers.Any(SyntaxKind.ReadOnlyKeyword))
            .Syntax(FieldType.Variables, variables.Count)
            .Syntax(CSharpNames.ContainingType, DeclarationFacts.KindOfType(containingType))
            .Syntax(CSharpNames.ContainingTypeWrittenAccess, containingType == null ? CSharpNames.None : AccessRules.WrittenAccess(containingType.Modifiers))
            .Syntax(CSharpNames.DocumentationPresent, DeclarationFacts.HasDocumentation(node))
            .ToList();
    }
}