using System.Collections.Generic;
using CF.Analysis.Reader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Style;

/// <summary>
/// Finds the declarations the SDK reports as IDE0036 in a parsed file: the ones whose modifiers are not in the order the
/// preference asks for.
/// </summary>
/// <remarks>
/// Types, their members and the accessors of those are looked at. Local functions and lambdas are not, as in the SDK, so no
/// body is entered.
/// </remarks>
internal static class ModifierOrdering
{
    /// <summary>
    /// Finds the modifiers to reorder.
    /// </summary>
    /// <param name="tree">The file.</param>
    /// <param name="option">The check as it holds for the file.</param>
    /// <returns>The places in the order of the file, one for each declaration.</returns>
    public static IReadOnlyList<StyleMatch> Find(SyntaxTree tree, StyleOption option)
    {
        var matches = new List<StyleMatch>();

        AddFromMembers(tree.GetCompilationUnitRoot().Members, option, new SourceLines(tree), matches);

        return matches;
    }

    private static void AddFromMembers(SyntaxList<MemberDeclarationSyntax> members, StyleOption option, SourceLines lines, List<StyleMatch> matches)
    {
        foreach(var member in members)
        {
            AddUnlessInOrder(member.Modifiers, option, lines, matches);

            if(member is BaseNamespaceDeclarationSyntax declaration)
            {
                AddFromMembers(declaration.Members, option, lines, matches);
            }
            else if(member is TypeDeclarationSyntax type)
            {
                AddFromMembers(type.Members, option, lines, matches);
            }
            else if(member is BasePropertyDeclarationSyntax property && property.AccessorList != null)
            {
                foreach(var accessor in property.AccessorList.Accessors)
                {
                    AddUnlessInOrder(accessor.Modifiers, option, lines, matches);
                }
            }
        }
    }

    private static void AddUnlessInOrder(SyntaxTokenList modifiers, StyleOption option, SourceLines lines, List<StyleMatch> matches)
    {
        if(AreInOrder(modifiers, option.Order))
            return;

        var first = modifiers[0];
        var last = modifiers[modifiers.Count - 1];
        var all = lines.SpanBetween(TextSpan.FromBounds(first.SpanStart, last.Span.End));
        var location = option.HasVisibleSuffix ? lines.SpanOf(first) : all;

        matches.Add(new StyleMatch(location, all));
    }

    private static bool AreInOrder(SyntaxTokenList modifiers, ModifierOrder order)
    {
        var highest = int.MinValue;

        foreach(var modifier in modifiers)
        {
            var rank = order.RankOf(modifier.Kind());

            if(rank < highest)
                return false;

            highest = rank;
        }

        return true;
    }
}