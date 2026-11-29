using System;
using System.Collections.Frozen;
using System.Collections.Generic;

namespace CF.Core.Rules;

/// <summary>Matches whole values, with ordinal literals, single-character wildcards and runs of any length.</summary>
internal static class RuleWildcard
{
    private static int WordSize { get; } = 64;

    public static bool Matches(ReadOnlySpan<char> value, ReadOnlySpan<char> pattern)
    {
        var firstStar = pattern.IndexOf('*');

        if(firstStar < 0)
            return value.Length == pattern.Length && MatchesAt(value, pattern);

        var lastStar = pattern.LastIndexOf('*');
        var prefix = pattern.Slice(0, firstStar);
        var suffix = pattern.Slice(lastStar + 1);

        if(value.Length < prefix.Length + suffix.Length || !MatchesAt(value, prefix) || !MatchesAt(value.Slice(value.Length - suffix.Length), suffix))
            return false;

        value = value.Slice(prefix.Length, value.Length - prefix.Length - suffix.Length);

        while(firstStar < lastStar)
        {
            var start = firstStar + 1;
            var length = pattern.Slice(start).IndexOf('*');

            firstStar = start + length;

            if(length == 0)
                continue;

            var segment = pattern.Slice(start, length);
            var match = Find(value, segment);

            if(match < 0)
                return false;

            value = value.Slice(match + length);
        }

        return true;
    }

    private static bool MatchesAt(ReadOnlySpan<char> value, ReadOnlySpan<char> pattern)
    {
        for(var i = 0; i < pattern.Length; i++)
        {
            if(pattern[i] != '?' && pattern[i] != value[i])
                return false;
        }

        return true;
    }

    private static int Find(ReadOnlySpan<char> value, ReadOnlySpan<char> segment)
    {
        if(segment.Length > value.Length)
            return -1;

        if(!segment.Contains('?'))
            return value.IndexOf(segment, StringComparison.Ordinal);

        // Each bit tracks a prefix of the segment that ends at the current character.
        // Updating all active prefixes together avoids restarting the scan at each possible match.
        var words = ((segment.Length - 1) / WordSize) + 1;
        var active = new ulong[words];
        var any = new ulong[words];
        var literals = BuildLiteralMasks(segment, any);
        var fullMatch = 1UL << ((segment.Length - 1) % WordSize);

        for(var i = 0; i < value.Length; i++)
        {
            var carry = 1UL;

            for(var j = 0; j < words; j++)
            {
                var next = active[j] >> (WordSize - 1);
                var accepts = any[j] | literals.GetValueOrDefault(new WildcardLiteralKey(j, value[i]));

                active[j] = ((active[j] << 1) | carry) & accepts;
                carry = next;
            }

            if((active[words - 1] & fullMatch) != 0)
                return i - segment.Length + 1;
        }

        return -1;
    }

    private static FrozenDictionary<WildcardLiteralKey, ulong> BuildLiteralMasks(ReadOnlySpan<char> segment, ulong[] any)
    {
        var literals = new Dictionary<WildcardLiteralKey, ulong>();

        for(var i = 0; i < segment.Length; i++)
        {
            var word = i / WordSize;
            var bit = 1UL << (i % WordSize);
            var letter = segment[i];

            if(letter == '?')
            {
                any[word] |= bit;
                continue;
            }

            var key = new WildcardLiteralKey(word, letter);

            literals[key] = literals.GetValueOrDefault(key) | bit;
        }

        return literals.ToFrozenDictionary();
    }
}