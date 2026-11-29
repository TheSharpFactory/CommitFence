using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CF.Core.Code;
using CF.Languages.CSharp.Catalog;
using CF.Languages.CSharp.Catalog.Types;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Languages.CSharp.Reader;

/// <summary>
/// The properties of a class.
/// </summary>
internal static class ClassProperties
{
    /// <summary>Builds the syntax properties of a class declaration.</summary>
    public static IReadOnlyList<Property> Create(ClassDeclarationSyntax node, SourceLines lines, string filePath)
    {
        return new PropertyList()
            .Syntax(CSharpNames.Name, node.Identifier.ValueText)
            .Syntax(CSharpNames.WrittenAccess, AccessRules.WrittenAccess(node.Modifiers))
            .Syntax(CSharpNames.Modifiers, DeclarationFacts.ModifierText(node.Modifiers))
            .Syntax(CSharpNames.ContainingType, DeclarationFacts.KindOfType(node.Parent as TypeDeclarationSyntax))
            .Syntax(CSharpNames.IsNested, node.Parent is TypeDeclarationSyntax)
            .Syntax(CSharpNames.IsNamedLikeFile, string.Equals(node.Identifier.ValueText, Path.GetFileNameWithoutExtension(filePath), StringComparison.Ordinal))
            .Syntax(ClassType.Folder, FolderOf(filePath))
            .Syntax(ClassType.BaseTypes, BaseTypesOf(node.BaseList))
            .Syntax(CSharpNames.IsPartial, node.Modifiers.Any(SyntaxKind.PartialKeyword))
            .Syntax(CSharpNames.Lines, lines.LineCount(node))
            .Syntax(CSharpNames.FitsOnOneLine, lines.FitsOnOneLine(node))
            .Syntax(CSharpNames.DocumentationPresent, DeclarationFacts.HasDocumentation(node))
            .Syntax(CSharpNames.Attributes, DeclarationFacts.AttributeNames(node.AttributeLists))
            .ToList();
    }

    private static string FolderOf(string filePath)
    {
        var normalized = filePath.Replace('\\', '/');
        var span = normalized.AsSpan();
        var lastSlash = span.LastIndexOf('/');

        if(lastSlash <= 0)
            return "/";

        var folder = span.Slice(0, lastSlash).Trim('/');

        while(folder.StartsWith("./".AsSpan(), StringComparison.Ordinal))
        {
            folder = folder.Slice(2).TrimStart('/');
        }

        if(folder.IsEmpty || folder.SequenceEqual(".".AsSpan()))
            return "/";

        return string.Concat("/", folder);
    }

    private static string BaseTypesOf(BaseListSyntax baseList)
    {
        if(baseList == null || baseList.Types.Count == 0)
            return string.Empty;

        var types = new string[baseList.Types.Count];

        for(var i = 0; i < baseList.Types.Count; i++)
        {
            types[i] = baseList.Types[i].Type.ToString();
        }

        return string.Join(", ", types);
    }
}