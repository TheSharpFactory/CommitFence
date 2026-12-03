using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CF.Analysis.Catalog;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Reader;

/// <summary>
/// The properties of a class.
/// </summary>
internal static class ClassProperties
{
    /// <summary>
    /// Builds the syntax properties of a class declaration; the two that read the file's name and folder are left out when
    /// there is no file path, and the one that reads the folder inside the project is left out when the project folder is not
    /// known.
    /// </summary>
    public static IReadOnlyList<Property> Create(ClassDeclarationSyntax node, SourceLines lines, string filePath, string projectFolder)
    {
        var properties = new PropertyList()
            .Syntax(CSharpNames.Name, node.Identifier.ValueText)
            .Syntax(CSharpNames.WrittenAccess, AccessRules.WrittenAccess(node.Modifiers))
            .Syntax(CSharpNames.Modifiers, DeclarationFacts.ModifierText(node.Modifiers))
            .Syntax(CSharpNames.ContainingType, DeclarationFacts.KindOfType(node.Parent as TypeDeclarationSyntax))
            .Syntax(CSharpNames.IsNested, node.Parent is TypeDeclarationSyntax);

        if(filePath != null)
        {
            properties.Syntax(CSharpNames.IsNamedLikeFile, string.Equals(node.Identifier.ValueText, Path.GetFileNameWithoutExtension(filePath), StringComparison.Ordinal));
            properties.Syntax(ClassType.Folder, FolderOf(filePath));

            AddFolderInProject(properties, filePath, projectFolder);
        }

        return properties
            .Syntax(ClassType.BaseTypes, BaseTypesOf(node.BaseList))
            .Syntax(CSharpNames.IsPartial, node.Modifiers.Any(SyntaxKind.PartialKeyword))
            .Syntax(CSharpNames.IsFileLocal, node.Modifiers.Any(SyntaxKind.FileKeyword))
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

    private static void AddFolderInProject(PropertyList properties, string filePath, string projectFolder)
    {
        if(projectFolder == null)
            return;

        var folderInProject = FolderInProjectOf(filePath, projectFolder);

        if(folderInProject != null)
            properties.Syntax(ClassType.FolderInProject, folderInProject);
    }

    // The path from the project's folder to the file's folder, starting with a slash; null when the file's folder is not
    // inside the project's, which only a caller that gives paths that do not belong together can cause.
    private static string FolderInProjectOf(string filePath, string projectFolder)
    {
        var file = filePath.Replace('\\', '/').AsSpan();
        var project = projectFolder.Replace('\\', '/').AsSpan().TrimEnd('/');
        var lastSlash = file.LastIndexOf('/');

        if(lastSlash < 0)
            return null;

        var folder = file.Slice(0, lastSlash);

        if(!folder.StartsWith(project, FilePaths.Comparison()))
            return null;

        var inside = folder.Slice(project.Length);

        if(inside.IsEmpty)
            return "/";

        if(inside[0] != '/')
            return null;

        return inside.ToString();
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