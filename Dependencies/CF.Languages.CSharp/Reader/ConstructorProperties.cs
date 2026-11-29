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
/// The properties of a constructor declaration.
/// </summary>
internal static class ConstructorProperties
{
    /// <summary>Reads the properties of one constructor declaration.</summary>
    public static IReadOnlyList<Property> Create(ConstructorDeclarationSyntax node, SourceLines lines)
    {
        var containingType = DeclarationFacts.ContainingType(node);

        return new PropertyList()
            .Syntax(CSharpNames.ParameterCount, node.ParameterList.Parameters.Count)
            .Syntax(CSharpNames.WrittenAccess, AccessRules.WrittenAccess(node.Modifiers))
            .Syntax(ConstructorType.IsStatic, node.Modifiers.Any(SyntaxKind.StaticKeyword))
            .Syntax(CSharpNames.ContainingType, DeclarationFacts.KindOfType(containingType))
            .Syntax(CSharpNames.ContainingTypeName, containingType == null ? string.Empty : containingType.Identifier.ValueText)
            .Syntax(CSharpNames.ContainingTypeWrittenAccess, containingType == null ? CSharpNames.None : AccessRules.WrittenAccess(containingType.Modifiers))
            .Syntax(CSharpNames.DocumentationPresent, DeclarationFacts.HasDocumentation(node))
            .Syntax(DocumentationCompleteness.PropertyName, DocumentationCompleteness.IsComplete(node))
            .Syntax(CSharpNames.Lines, lines.LineCount(node))
            .ToList();
    }
}