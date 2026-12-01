using System;
using System.Collections.Generic;

namespace CF.Analysis.Fixing;

/// <summary>
/// Where the proof of the comments is in the comments of the original: the comment it is in and the next line of it that the
/// fixed text has to show.
/// </summary>
internal sealed class CommentWalk
{
    private readonly IReadOnlyList<CommentLines> _comments;
    private readonly CommentLines[] _claimedBy;

    public CommentWalk(IReadOnlyList<CommentLines> comments)
    {
        _comments = comments;
        _claimedBy = new CommentLines[comments.Count];
    }

    /// <summary>How many comments the original has.</summary>
    public int Count
    {
        get
        {
            return _comments.Count;
        }
    }

    /// <summary>The comment of the original the proof is in.</summary>
    public int Current { get; private set; }

    /// <summary>The next line of the comment the proof is in.</summary>
    public int Line { get; private set; }

    /// <summary>A comment of the original.</summary>
    /// <param name="index">Its number.</param>
    public CommentLines CommentAt(int index)
    {
        return _comments[index];
    }

    /// <summary>The comment of the original the proof is in.</summary>
    public CommentLines CurrentComment()
    {
        return _comments[Current];
    }

    /// <summary>Whether every line of the comment the proof is in has been found in the fixed text.</summary>
    public bool CurrentIsDone()
    {
        return Current < _comments.Count && Line == _comments[Current].Lines.Count;
    }

    /// <summary>Notes that a comment of the fixed text took the lines of a comment of the original.</summary>
    /// <param name="original">The number of the comment of the original.</param>
    /// <param name="claimant">The comment of the fixed text.</param>
    public void NoteClaim(int original, CommentLines claimant)
    {
        _claimedBy[original] = claimant;
    }

    /// <summary>The comment of the fixed text that took the lines of a comment of the original; nothing when none did.</summary>
    /// <param name="original">The number of the comment of the original.</param>
    public CommentLines ClaimedBy(int original)
    {
        return _claimedBy[original];
    }

    /// <summary>Goes back to a place noted before.</summary>
    /// <param name="current">The comment of the original.</param>
    /// <param name="line">The next line of it.</param>
    public void Return(int current, int line)
    {
        Current = current;
        Line = line;
    }

    /// <summary>Goes on to the next comment of the original.</summary>
    public void Next()
    {
        Current++;
        Line = 0;
    }

    /// <summary>
    /// Whether the line of the fixed text is the next line of the comment of the original, and takes it when it is. A comment
    /// of the original that is whole is not read on into the next one. The first line of a comment stands after its indentation,
    /// which is outside the comment: moved down by a line put above it, it stands after the white space of its line.
    /// </summary>
    /// <param name="line">The line of the fixed text.</param>
    /// <param name="isFirst">Whether it is the first line of its comment.</param>
    public bool TakesNext(string line, bool isFirst)
    {
        if(Current >= _comments.Count || CurrentIsDone())
            return false;

        var expected = _comments[Current].Lines[Line];
        var same = string.CompareOrdinal(line, expected) == 0;

        if(!same && Line == 0 && !isFirst)
            same = line.AsSpan().TrimStart(" \t").SequenceEqual(expected.AsSpan());

        if(!same)
            return false;

        Line++;

        return true;
    }
}