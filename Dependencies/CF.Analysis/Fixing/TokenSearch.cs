using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// Lines the tokens of the original text up with the tokens of the fixed text when the walk of <see cref="TokenAlignment" />
/// cannot: a token text declared both as added and as removed can be matched, or be removed in one place and added in another,
/// and which is right shows only further on. Every way is tried, with the states already known to fail set aside; the tokens
/// line up when one way uses every token declared, each exactly as many times as it was declared. A text that is too long to try
/// in full, or goes too deep, does not line up.
/// </summary>
internal sealed class TokenSearch
{
    private static int MaxStates { get; } = 100000;

    private static int MaxDepth { get; } = 1500;

    private readonly Dictionary<string, int> _index = new Dictionary<string, int>(StringComparer.Ordinal);
    private readonly List<int> _addedLeft = new List<int>();
    private readonly List<int> _removedLeft = new List<int>();
    private readonly HashSet<string> _failed = new HashSet<string>(StringComparer.Ordinal);
    private int _left;
    private int _states;
    private int _depth;

    /// <summary>The tokens of the original text.</summary>
    public IReadOnlyList<SyntaxToken> Before { get; init; }

    /// <summary>The tokens of the fixed text.</summary>
    public IReadOnlyList<SyntaxToken> After { get; init; }

    /// <summary>The tokens the writers declared they add.</summary>
    public IReadOnlyList<string> Added { get; init; }

    /// <summary>The tokens the writers declared they remove.</summary>
    public IReadOnlyList<string> Removed { get; init; }

    /// <summary>
    /// For each token of the original text, the number of the token of the fixed text it lines up with, or -1 for a token that is
    /// gone; filled by <see cref="Aligns" />.
    /// </summary>
    public List<int> Kept { get; } = new List<int>();

    /// <summary>Whether the tokens line up exactly.</summary>
    public bool Aligns()
    {
        for(var i = 0; i < Before.Count; i++)
        {
            Kept.Add(-1);
        }

        foreach(var text in Added)
        {
            _addedLeft[Slot(text)]++;
            _left++;
        }

        foreach(var text in Removed)
        {
            _removedLeft[Slot(text)]++;
            _left++;
        }

        return Walk(0, 0);
    }

    private int Slot(string text)
    {
        if(_index.TryGetValue(text, out var slot))
            return slot;

        slot = _index.Count;
        _index.Add(text, slot);
        _addedLeft.Add(0);
        _removedLeft.Add(0);

        return slot;
    }

    // Matches the tokens that have no other way, then tries the ways at the first token that has.
    private bool Walk(int i, int j)
    {
        var start = i;

        _depth++;

        while(i < Before.Count && j < After.Count && IsSame(Before[i], After[j]) && !IsDeclared(Before[i].Text))
        {
            Kept[i] = j;
            i++;
            j++;
        }

        var aligned = _depth <= MaxDepth && Try(i, j);

        if(!aligned)
            Forget(start, i);

        _depth--;

        return aligned;
    }

    private bool Try(int i, int j)
    {
        if(i == Before.Count && j == After.Count)
            return _left == 0;

        var key = KeyOf(i, j);

        if(_failed.Contains(key) || _states >= MaxStates)
            return false;

        _states++;

        if(i < Before.Count && j < After.Count && IsSame(Before[i], After[j]) && TryMatch(i, j))
            return true;

        if(j < After.Count && TryAdd(i, j))
            return true;

        if(i < Before.Count && TryRemove(i, j))
            return true;

        _failed.Add(key);

        return false;
    }

    private bool TryMatch(int i, int j)
    {
        Kept[i] = j;

        if(Walk(i + 1, j + 1))
            return true;

        Kept[i] = -1;

        return false;
    }

    private bool TryAdd(int i, int j)
    {
        if(!_index.TryGetValue(After[j].Text, out var slot) || _addedLeft[slot] == 0)
            return false;

        _addedLeft[slot]--;
        _left--;

        if(Walk(i, j + 1))
            return true;

        _addedLeft[slot]++;
        _left++;

        return false;
    }

    private bool TryRemove(int i, int j)
    {
        if(!_index.TryGetValue(Before[i].Text, out var slot) || _removedLeft[slot] == 0)
            return false;

        _removedLeft[slot]--;
        _left--;

        if(Walk(i + 1, j))
            return true;

        _removedLeft[slot]++;
        _left++;

        return false;
    }

    private bool IsDeclared(string text)
    {
        if(!_index.TryGetValue(text, out var slot))
            return false;

        return _addedLeft[slot] > 0 || _removedLeft[slot] > 0;
    }

    // Takes back the matches made from one token of the original text up to another.
    private void Forget(int from, int to)
    {
        for(var i = from; i < to; i++)
        {
            Kept[i] = -1;
        }
    }

    // Where the walk is, and how much of each declared token is left: the same place with the same tokens left gives the same answer.
    private string KeyOf(int beforeAt, int afterAt)
    {
        var key = new StringBuilder();

        key.Append(beforeAt.ToString(CultureInfo.InvariantCulture));
        key.Append(',');
        key.Append(afterAt.ToString(CultureInfo.InvariantCulture));

        for(var i = 0; i < _addedLeft.Count; i++)
        {
            key.Append(';');
            key.Append(_addedLeft[i].ToString(CultureInfo.InvariantCulture));
            key.Append(',');
            key.Append(_removedLeft[i].ToString(CultureInfo.InvariantCulture));
        }

        return key.ToString();
    }

    private static bool IsSame(SyntaxToken before, SyntaxToken after)
    {
        return before.RawKind == after.RawKind && string.CompareOrdinal(before.Text, after.Text) == 0;
    }
}