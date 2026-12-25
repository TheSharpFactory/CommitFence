using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Analysis.Style;

/// <summary>
/// The order a preference asks of the modifiers of a declaration. They are in order when no rank is lower than the one
/// before it.
/// </summary>
internal sealed class ModifierOrder
{
    private static int Unlisted { get; } = int.MaxValue - 1;
    private static int Partial { get; } = int.MaxValue;

    private readonly FrozenDictionary<SyntaxKind, int> _ranks;

    private ModifierOrder(FrozenDictionary<SyntaxKind, int> ranks)
    {
        _ranks = ranks;
    }

    /// <summary>
    /// Reads a comma-separated list the way the SDK's analyzer does: the compiler tells which words the language has,
    /// so a new modifier needs no change here, and an empty entry is passed over.
    /// </summary>
    /// <param name="value">The preference without its severity.</param>
    /// <returns>The order, or null when a word is not one of the language's or there is none.</returns>
    public static ModifierOrder Read(ReadOnlySpan<char> value)
    {
        var ranks = new Dictionary<SyntaxKind, int>();
        var place = 0;

        foreach(var range in value.Split(','))
        {
            var word = value[range].Trim().ToString();

            if(word.Length == 0)
                continue;

            var kind = SyntaxFacts.GetKeywordKind(word);

            if(kind == SyntaxKind.None)
                kind = SyntaxFacts.GetContextualKeywordKind(word);

            if(kind == SyntaxKind.None)
                return null;

            ranks[kind] = place;
            place++;
        }

        if(ranks.Count == 0)
            return null;

        return new ModifierOrder(ranks.ToFrozenDictionary());
    }

    /// <summary>
    /// The place of a modifier. The ones the preference does not list share one place after the listed ones, and
    /// "partial" comes last even when it is listed.
    /// </summary>
    public int RankOf(SyntaxKind modifier)
    {
        if(modifier == SyntaxKind.PartialKeyword)
            return Partial;

        return _ranks.TryGetValue(modifier, out var rank) ? rank : Unlisted;
    }
}