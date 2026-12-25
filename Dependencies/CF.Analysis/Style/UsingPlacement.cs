using System.Collections.Generic;
using CF.Analysis.Reader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Style;

/// <summary>
/// Finds the using directives the SDK reports as IDE0065 in a parsed file: the ones on the other side of the namespace than
/// the preference asks for. A global one has only one place to be and is never reported.
/// </summary>
/// <remarks>
/// A directive is asked to go inside only where one namespace holds all the code of the file. The SDK also reports a file
/// with several or nested namespaces, but its own fix leaves such a file as it is, so nothing is asked there.
/// </remarks>
internal static class UsingPlacement
{
    /// <summary>
    /// Finds the directives to move.
    /// </summary>
    /// <param name="tree">The file.</param>
    /// <param name="option">The check as it holds for the file.</param>
    /// <returns>The places in the order of the file, each the whole directive.</returns>
    public static IReadOnlyList<StyleMatch> Find(SyntaxTree tree, StyleOption option)
    {
        var root = tree.GetCompilationUnitRoot();
        var lines = new SourceLines(tree);
        var matches = new List<StyleMatch>();

        if(option.Choice != StylePreference.UsingsInsideNamespace)
        {
            AddFromNamespaces(root.Members, option, lines, matches);
        }
        else if(HasOneNamespaceForAll(root))
        {
            AddDirectives(root.Usings, option, lines, matches);
        }

        return matches;
    }

    private static bool HasOneNamespaceForAll(CompilationUnitSyntax root)
    {
        if(root.Externs.Count != 0 || root.AttributeLists.Count != 0 || root.Members.Count != 1)
            return false;

        if(root.Members[0] is BaseNamespaceDeclarationSyntax only)
        {
            foreach(var member in only.Members)
            {
                if(member is BaseNamespaceDeclarationSyntax)
                    return false;
            }

            return true;
        }

        return false;
    }

    private static void AddFromNamespaces(SyntaxList<MemberDeclarationSyntax> members, StyleOption option, SourceLines lines, List<StyleMatch> matches)
    {
        foreach(var member in members)
        {
            if(member is BaseNamespaceDeclarationSyntax declaration)
            {
                AddDirectives(declaration.Usings, option, lines, matches);
                AddFromNamespaces(declaration.Members, option, lines, matches);
            }
        }
    }

    private static void AddDirectives(SyntaxList<UsingDirectiveSyntax> directives, StyleOption option, SourceLines lines, List<StyleMatch> matches)
    {
        var skipsAliases = option.Choice == StylePreference.UsingsOutsideNamespaceIgnoringAliases;

        foreach(var directive in directives)
        {
            if(directive.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword))
                continue;

            if(skipsAliases && directive.Alias != null)
                continue;

            var place = lines.SpanOf(directive);

            matches.Add(new StyleMatch(place, place));
        }
    }
}