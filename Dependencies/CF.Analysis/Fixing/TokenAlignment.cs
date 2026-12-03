using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// Lines the tokens of the original text up with the tokens of the fixed text: the same tokens in the same order, except the
/// tokens the writers declared they add and remove. Where a token of the fixed text is declared as added and the token of the
/// original text is declared as removed, both can be the way on; with a look ahead the one that lets the original continue is
/// chosen, without it the added one is.
/// </summary>
internal sealed class TokenAlignment
{
    private int _i;
    private int _j;

    /// <summary>The tokens of the original text.</summary>
    public IReadOnlyList<SyntaxToken> Before { get; init; }

    /// <summary>The tokens of the fixed text.</summary>
    public IReadOnlyList<SyntaxToken> After { get; init; }

    /// <summary>The tokens the writers declared they add, each used up as it is found.</summary>
    public List<string> Added { get; init; }

    /// <summary>The tokens the writers declared they remove, each used up as it is found.</summary>
    public List<string> Removed { get; init; }

    /// <summary>The original text, to say on which line a token is.</summary>
    public FixWalk Original { get; init; }

    /// <summary>True to choose, where both ways are open, the one the next token of the original text shows.</summary>
    public bool LooksAhead { get; init; }

    /// <summary>
    /// For each token of the original text, the number of the token of the fixed text it lines up with, or -1 for a token that is
    /// gone; filled by <see cref="Failure" />.
    /// </summary>
    public List<int> Kept { get; } = new List<int>();

    /// <summary>The reason the two do not line up, or nothing when they do.</summary>
    public string Failure()
    {
        for(var i = 0; i < Before.Count; i++)
        {
            Kept.Add(-1);
        }

        while(_i < Before.Count && _j < After.Count)
        {
            if(IsSame(Before[_i], After[_j]))
            {
                Kept[_i] = _j;
                _i++;
                _j++;

                continue;
            }

            if(!StepOverDifference())
                return Differs(Before[_i], After[_j]);
        }

        return FailureAtTheEnd();
    }

    // One way on at a place where the tokens differ: a token added or a token removed; false when neither is declared.
    private bool StepOverDifference()
    {
        var canAdd = Added.Contains(After[_j].Text);
        var canRemove = Removed.Contains(Before[_i].Text);

        if(canAdd && canRemove && LooksAhead)
            canAdd = !RemovedRunEndsAt(After[_j]);

        if(canAdd)
        {
            TakeOut(Added, After[_j].Text);
            _j++;

            return true;
        }

        if(!canRemove)
            return false;

        TakeOut(Removed, Before[_i].Text);
        _i++;

        return true;
    }

    // Whether the tokens of the original text from here on that are declared removed, taken together, end where the token is.
    private bool RemovedRunEndsAt(SyntaxToken token)
    {
        var left = new List<string>(Removed);
        var k = _i;

        while(k < Before.Count && TakeOut(left, Before[k].Text))
        {
            k++;
        }

        return k < Before.Count && IsSame(Before[k], token);
    }

    private string FailureAtTheEnd()
    {
        for(; _j < After.Count; _j++)
        {
            if(!TakeOut(Added, After[_j].Text))
                return RunReasons.CodeChanged("the fixed text has the token " + RunReasons.Quoted(After[_j].Text) + " that was not there");
        }

        for(; _i < Before.Count; _i++)
        {
            if(!TakeOut(Removed, Before[_i].Text))
                return RunReasons.CodeChanged("the token " + RunReasons.Quoted(Before[_i].Text) + " at line " + Original.LineOf(Before[_i].SpanStart) + " is gone");
        }

        if(Added.Count > 0 || Removed.Count > 0)
            return RunReasons.CodeChanged("a token a writer declared was not found: " + RunReasons.Quoted(Added.Count > 0 ? Added[0] : Removed[0]));

        return null;
    }

    private string Differs(SyntaxToken before, SyntaxToken after)
    {
        return RunReasons.CodeChanged("the token " + RunReasons.Quoted(before.Text) + " at line " + Original.LineOf(before.SpanStart) + " became " + RunReasons.Quoted(after.Text));
    }

    private static bool IsSame(SyntaxToken before, SyntaxToken after)
    {
        return before.RawKind == after.RawKind && string.CompareOrdinal(before.Text, after.Text) == 0;
    }

    // One declared token with this text is used up; false when none is left.
    private static bool TakeOut(List<string> declared, string text)
    {
        for(var i = 0; i < declared.Count; i++)
        {
            if(string.CompareOrdinal(declared[i], text) == 0)
            {
                declared.RemoveAt(i);

                return true;
            }
        }

        return false;
    }
}