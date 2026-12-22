using System;
using System.Collections.Generic;

namespace CF.Core.Structure;

/// <summary>
/// Matches whole paths using ordinal characters, treating slash and backslash as the same separator.
/// </summary>
internal static class PathFilter
{
    /// <summary>
    /// True when there are no patterns, or when any pattern matches the whole path.
    /// </summary>
    /// <param name="patterns">Path patterns in which ? matches one nonseparator, * matches within a segment,
    /// ** matches across separators and **/ matches zero or more folder prefixes.</param>
    /// <param name="path">The path to match.</param>
    /// <returns>Whether the path is included.</returns>
    public static bool Matches(IReadOnlyList<string> patterns, string path)
    {
        if(patterns.Count == 0)
            return true;

        var text = path.AsSpan();

        for(var i = 0; i < patterns.Count; i++)
        {
            if(MatchesPattern(patterns[i].AsSpan(), text))
                return true;
        }

        return false;
    }

    private static bool MatchesPattern(ReadOnlySpan<char> pattern, ReadOnlySpan<char> path)
    {
        for(var i = 0; i < pattern.Length; i++)
        {
            var character = pattern[i];

            if(character == '*' || character == '?')
                return MatchesWildcards(pattern.Slice(i), path.Slice(i));

            if(i == path.Length || !MatchesLiteral(character, path[i]))
                return false;
        }

        return pattern.Length == path.Length;
    }

    private static bool MatchesWildcards(ReadOnlySpan<char> pattern, ReadOnlySpan<char> path)
    {
        var reachable = path.Length < 256 ? (Span<bool>)stackalloc bool[path.Length + 1] : new bool[path.Length + 1];

        reachable.Clear();
        reachable[0] = true;

        // Each offset records whether the tokens processed so far can consume that much of the path.
        for(var i = 0; i < pattern.Length; i++)
        {
            var character = pattern[i];

            if(character != '*')
            {
                AdvanceCharacter(path, reachable, character);
                continue;
            }

            var isRecursive = i + 1 < pattern.Length && pattern[i + 1] == '*';

            if(!isRecursive)
            {
                AdvanceStar(path, reachable, false);
                continue;
            }

            i++;

            if(i + 1 < pattern.Length && IsSeparator(pattern[i + 1]))
            {
                AdvanceFolders(path, reachable);
                i++;
                continue;
            }

            AdvanceStar(path, reachable, true);
        }

        return reachable[path.Length];
    }

    private static void AdvanceCharacter(ReadOnlySpan<char> path, Span<bool> reachable, char pattern)
    {
        // Read the previous offsets before the update reaches them.
        for(var i = path.Length; i > 0; i--)
        {
            var character = path[i - 1];
            var matches = pattern == '?' ? !IsSeparator(character) : MatchesLiteral(pattern, character);

            reachable[i] = reachable[i - 1] && matches;
        }

        reachable[0] = false;
    }

    private static void AdvanceStar(ReadOnlySpan<char> path, Span<bool> reachable, bool crossesSeparators)
    {
        for(var i = 0; i < path.Length; i++)
        {
            if(reachable[i] && (crossesSeparators || !IsSeparator(path[i])))
                reachable[i + 1] = true;
        }
    }

    private static void AdvanceFolders(ReadOnlySpan<char> path, Span<bool> reachable)
    {
        var canStart = reachable[0];

        // Keep the old offsets for the empty match and add offsets immediately after reachable separators.
        for(var i = 0; i < path.Length; i++)
        {
            var next = i + 1;
            var canEnd = canStart && IsSeparator(path[i]);

            canStart = canStart || reachable[next];
            reachable[next] = reachable[next] || canEnd;
        }
    }

    private static bool MatchesLiteral(char pattern, char character)
    {
        return pattern == character || (IsSeparator(pattern) && IsSeparator(character));
    }

    private static bool IsSeparator(char character)
    {
        return character == '/' || character == '\\';
    }
}