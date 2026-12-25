using System;
using System.Collections.Generic;
using CF.Analysis.Reader;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Style;

/// <summary>
/// Finds the namespace the SDK reports as IDE0160 or IDE0161 in a parsed file: one that is not written the way the
/// preference asks and can be.
/// </summary>
/// <remarks>
/// Only a namespace that is alone at the top of its file and holds no other can change its form. File-scoped namespaces
/// came with C# 10, so one is asked for only in a project known to compile as that or newer: the tree does not tell, since
/// every file is parsed as the newest C#.
/// </remarks>
internal static class NamespaceDeclarations
{
    private static Version FirstWithFileScoped { get; } = new Version(10, 0);

    /// <summary>
    /// Finds the namespace to change.
    /// </summary>
    /// <param name="tree">The file.</param>
    /// <param name="option">The check as it holds for the file.</param>
    /// <param name="project">The file's own project; null when none is known.</param>
    /// <returns>The place, or nothing.</returns>
    public static IReadOnlyList<StyleMatch> Find(SyntaxTree tree, StyleOption option, ProjectContext project)
    {
        var members = tree.GetCompilationUnitRoot().Members;

        if(members.Count != 1)
            return Array.Empty<StyleMatch>();

        if(option.Choice == StylePreference.BlockScopedNamespace && members[0] is FileScopedNamespaceDeclarationSyntax fileScoped)
            return MatchAt(tree, option, fileScoped, fileScoped.SemicolonToken.Span.End);

        if(option.Choice == StylePreference.FileScopedNamespace && members[0] is NamespaceDeclarationSyntax block && CanLoseItsBraces(block, project))
            return MatchAt(tree, option, block, block.Name.Span.End);

        return Array.Empty<StyleMatch>();
    }

    private static bool CanLoseItsBraces(NamespaceDeclarationSyntax block, ProjectContext project)
    {
        if(project == null || project.LanguageVersion == null || project.LanguageVersion < FirstWithFileScoped)
            return false;

        // code that is still being written
        if(block.Name.IsMissing || block.OpenBraceToken.IsMissing || block.CloseBraceToken.IsMissing)
            return false;

        foreach(var member in block.Members)
        {
            if(member is BaseNamespaceDeclarationSyntax)
                return false;
        }

        return true;
    }

    // the body is not part of the reach: a change inside it did not write the namespace
    private static StyleMatch[] MatchAt(SyntaxTree tree, StyleOption option, BaseNamespaceDeclarationSyntax declaration, int headerEnd)
    {
        var lines = new SourceLines(tree);
        var header = lines.SpanBetween(TextSpan.FromBounds(declaration.NamespaceKeyword.SpanStart, headerEnd));
        var location = option.HasVisibleSuffix ? lines.SpanOf(declaration.Name) : header;

        return new StyleMatch[] { new StyleMatch(location, header) };
    }
}