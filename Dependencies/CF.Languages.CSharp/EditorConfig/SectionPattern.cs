using System;
using System.Collections.Generic;

namespace CF.Languages.CSharp.EditorConfig;

/// <summary>
/// The pattern of an .editorconfig section, such as *.cs or src/**.cs or *.{cs,vb}, and whether it matches a path
/// relative to the folder of the file (written with forward slashes). Case counts, as in the compiler.
/// </summary>
internal sealed class SectionPattern
{
    private static string SpecialCharacters { get; } = "*?[\\";

    private readonly bool _anchored;
    private readonly IReadOnlyList<string> _branches;

    public SectionPattern(string glob)
    {
        // Read from the section as written, before its braces are expanded: a slash in one alternative anchors them all.
        _anchored = glob.Contains('/');

        var relative = glob.StartsWith('/') ? glob.AsSpan(1).ToString() : glob;

        _branches = ExpandBraces(relative);
    }

    public bool Matches(string relativePath)
    {
        var path = relativePath.AsSpan();
        var reachable = path.Length < 256 ? (Span<bool>)stackalloc bool[path.Length + 1] : new bool[path.Length + 1];

        for(var i = 0; i < _branches.Count; i++)
        {
            if(MatchesBranch(_branches[i], path, reachable, _anchored))
                return true;
        }

        return false;
    }

    private static List<string> ExpandBraces(string glob)
    {
        var group = FindGroup(glob);

        if(group == null)
            return new List<string> { glob };

        var bounds = new List<int>(group.Commas.Count + 2);

        bounds.Add(group.Open);
        bounds.AddRange(group.Commas);
        bounds.Add(group.Close);

        var span = glob.AsSpan();
        var prefix = span.Slice(0, group.Open);
        var suffix = span.Slice(group.Close + 1);
        var expanded = new List<string>();

        for(var i = 0; i < bounds.Count - 1; i++)
        {
            var item = span.Slice(bounds[i] + 1, bounds[i + 1] - bounds[i] - 1);

            expanded.AddRange(ExpandBraces(string.Concat(prefix, item, suffix)));
        }

        return expanded;
    }

    private static BraceGroup FindGroup(string glob)
    {
        for(var i = 0; i < glob.Length; i++)
        {
            if(glob[i] == '\\')
            {
                i++;
                continue;
            }

            if(glob[i] == '[')
            {
                i = FindClassEnd(glob, i);
                continue;
            }

            var group = glob[i] == '{' ? ReadGroup(glob, i) : null;

            if(group != null)
                return group;
        }

        return null;
    }

    private static BraceGroup ReadGroup(string glob, int open)
    {
        var commas = new List<int>();
        var depth = 0;

        for(var index = open; index < glob.Length; index++)
        {
            var current = glob[index];

            if(current == '\\')
            {
                index++;
            }
            else if(current == '[')
            {
                index = FindClassEnd(glob, index);
            }
            else if(current == '{')
            {
                depth++;
            }
            else if(current == ',' && depth == 1)
            {
                commas.Add(index);
            }
            else if(current == '}' && --depth == 0)
            {
                return commas.Count > 0 ? new BraceGroup(open, index, commas) : null;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns the index of the bracket that closes the character class opened at the index, or the index itself when the
    /// opening bracket is an ordinary character: nothing closes it, or there is nothing to match between the two.
    /// </summary>
    private static int FindClassEnd(ReadOnlySpan<char> text, int open)
    {
        var body = open + 1;

        if(body < text.Length && text[body] == '!')
            body++;

        for(var index = body; index < text.Length; index++)
        {
            if(text[index] == '\\')
            {
                index++;
            }
            else if(text[index] == ']')
            {
                return index > body ? index : open;
            }
        }

        return open;
    }

    /// <summary>
    /// Whether one alternative matches the whole path. Each offset of the buffer records whether the part of the
    /// alternative read so far can end there; what the buffer held before does not matter.
    /// </summary>
    private static bool MatchesBranch(ReadOnlySpan<char> branch, ReadOnlySpan<char> path, Span<bool> reachable, bool anchored)
    {
        // An anchored alternative starts where the path does, so its first text rules out most paths by itself.
        var start = anchored ? FindSpecial(branch, 0) : 0;

        if(!path.StartsWith(branch.Slice(0, start)))
            return false;

        var rest = path.Slice(start);
        var offsets = reachable.Slice(start);

        MarkStarts(rest, offsets, anchored);

        for(var i = start; i < branch.Length; i++)
        {
            var current = branch[i];
            var hasNext = i + 1 < branch.Length;

            if(current == '*')
            {
                var crossesFolders = hasNext && branch[i + 1] == '*';

                AdvanceStar(rest, offsets, crossesFolders);

                if(crossesFolders)
                    i++;

                continue;
            }

            if(current == '?')
            {
                AdvanceQuestionMark(rest, offsets);
                continue;
            }

            var classEnd = current == '[' ? FindClassEnd(branch, i) : i;

            if(classEnd > i)
            {
                AdvanceClass(rest, offsets, branch.Slice(i + 1, classEnd - i - 1));
                i = classEnd;
                continue;
            }

            // A backslash that ends the alternative escapes nothing and is an ordinary character.
            if(current == '\\' && hasNext)
                i++;

            var end = FindSpecial(branch, i + 1);
            var text = branch.Slice(i, end - i);

            // Text that ends the alternative can only be the end of the path.
            if(end == branch.Length)
                return rest.EndsWith(text) && offsets[rest.Length - text.Length];

            AdvanceText(rest, offsets, text);
            i = end - 1;
        }

        return offsets[rest.Length];
    }

    /// <summary>
    /// Returns the index of the first character from the start on that may not stand for itself, or the length of the
    /// alternative when there is none.
    /// </summary>
    private static int FindSpecial(ReadOnlySpan<char> branch, int start)
    {
        var offset = branch.Slice(start).IndexOfAny(SpecialCharacters);

        return offset < 0 ? branch.Length : start + offset;
    }

    private static void MarkStarts(ReadOnlySpan<char> path, Span<bool> reachable, bool anchored)
    {
        reachable.Clear();
        reachable[0] = true;

        if(anchored)
            return;

        for(var i = 0; i < path.Length; i++)
        {
            if(path[i] == '/')
                reachable[i + 1] = true;
        }
    }

    private static void AdvanceStar(ReadOnlySpan<char> path, Span<bool> reachable, bool crossesFolders)
    {
        var offset = reachable.IndexOf(true);

        while(offset >= 0)
        {
            var slash = crossesFolders ? -1 : path.Slice(offset).IndexOf('/');
            var end = slash < 0 ? path.Length : offset + slash;

            reachable.Slice(offset, end - offset + 1).Fill(true);

            var next = reachable.Slice(end + 1).IndexOf(true);

            offset = next < 0 ? -1 : end + 1 + next;
        }
    }

    private static void AdvanceQuestionMark(ReadOnlySpan<char> path, Span<bool> reachable)
    {
        // Backwards, so that each offset is read before it is replaced.
        for(var offset = reachable.LastIndexOf(true); offset >= 0; offset = reachable.Slice(0, offset).LastIndexOf(true))
        {
            reachable[offset] = false;

            if(offset < path.Length && path[offset] != '/')
                reachable[offset + 1] = true;
        }
    }

    private static void AdvanceClass(ReadOnlySpan<char> path, Span<bool> reachable, ReadOnlySpan<char> body)
    {
        // Backwards, so that each offset is read before it is replaced.
        for(var offset = reachable.LastIndexOf(true); offset >= 0; offset = reachable.Slice(0, offset).LastIndexOf(true))
        {
            reachable[offset] = false;

            if(offset < path.Length && MatchesClass(body, path[offset]))
                reachable[offset + 1] = true;
        }
    }

    private static void AdvanceText(ReadOnlySpan<char> path, Span<bool> reachable, ReadOnlySpan<char> text)
    {
        // Backwards, so that each offset is read before it is replaced.
        for(var offset = reachable.LastIndexOf(true); offset >= 0; offset = reachable.Slice(0, offset).LastIndexOf(true))
        {
            reachable[offset] = false;

            if(path.Slice(offset).StartsWith(text))
                reachable[offset + text.Length] = true;
        }
    }

    /// <summary>
    /// Whether the text between two brackets accepts the character, a slash like any other. A range whose ends are in the
    /// wrong order makes the whole class accept nothing, even when it is negated.
    /// </summary>
    private static bool MatchesClass(ReadOnlySpan<char> body, char value)
    {
        var isNegated = body[0] == '!';
        var isMember = false;
        var index = isNegated ? 1 : 0;

        while(index < body.Length)
        {
            index = SkipEscape(body, index);

            var first = body[index];
            var last = first;

            index++;

            // A dash is a range only between two characters; the last one of the class is an ordinary character.
            if(index + 1 < body.Length && body[index] == '-')
            {
                index = SkipEscape(body, index + 1);
                last = body[index];
                index++;
            }

            if(first > last)
                return false;

            if(value >= first && value <= last)
                isMember = true;
        }

        return isMember != isNegated;
    }

    /// <summary>
    /// Returns the index of the character a backslash at the index escapes, or the index itself. The body of a class never
    /// ends with such a backslash, because it would have escaped the closing bracket.
    /// </summary>
    private static int SkipEscape(ReadOnlySpan<char> body, int index)
    {
        return body[index] == '\\' ? index + 1 : index;
    }
}