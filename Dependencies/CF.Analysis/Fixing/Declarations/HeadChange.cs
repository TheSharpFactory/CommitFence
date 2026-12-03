using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// What setting a value changes in the text the model writes: the tokens that go and the tokens that come, at one place.
/// Only the keywords the word stands for may differ; anything else that differs is the reason the value is not written.
/// </summary>
internal sealed class HeadChange
{
    private HeadChange(int start, int removedCount, IReadOnlyList<HeadToken> added, string reason)
    {
        Start = start;
        RemovedCount = removedCount;
        Added = added;
        Reason = reason;
    }

    /// <summary>The position, among the tokens of the head, of the first token that goes, or of the token the new ones come before.</summary>
    public int Start { get; }

    /// <summary>How many tokens go, from Start on.</summary>
    public int RemovedCount { get; }

    /// <summary>The tokens that come, in order, as the writer wrote them.</summary>
    public IReadOnlyList<HeadToken> Added { get; }

    /// <summary>Why the value is not written, in plain words; nothing when it is.</summary>
    public string Reason { get; }

    /// <summary>Compares the text the model wrote before the value was set with the text it writes after.</summary>
    /// <param name="before">The tokens of the head before the value was set.</param>
    /// <param name="after">The tokens of the head after the value was set.</param>
    /// <param name="word">The word that was set.</param>
    /// <param name="value">The value it was set to.</param>
    public static HeadChange Between(IReadOnlyList<HeadToken> before, IReadOnlyList<HeadToken> after, IDeclarationWord word, PropertyValue value)
    {
        var start = CommonStart(before, after);
        var end = CommonEnd(before, after, start);
        var removedCount = before.Count - start - end;
        var added = Slice(after, start, after.Count - start - end);

        if(removedCount == 0 && added.Count == 0)
            return Refused(DeclarationReasons.ChangesNothing(value));

        var other = FirstNotStoodFor(before, start, removedCount, word);

        if(other == null)
            other = FirstNotStoodFor(added, 0, added.Count, word);

        if(other != null)
            return Refused(DeclarationReasons.ChangesOther(value, other));

        return new HeadChange(start, removedCount, added, null);
    }

    private static HeadChange Refused(string reason)
    {
        return new HeadChange(0, 0, new List<HeadToken>(), reason);
    }

    private static int CommonStart(IReadOnlyList<HeadToken> before, IReadOnlyList<HeadToken> after)
    {
        var start = 0;

        while(start < before.Count && start < after.Count && before[start].IsSameAs(after[start]))
        {
            start++;
        }

        return start;
    }

    // How many tokens the two end with in common, not counting those they have in common at the start.
    private static int CommonEnd(IReadOnlyList<HeadToken> before, IReadOnlyList<HeadToken> after, int start)
    {
        var end = 0;

        while(start + end < before.Count && start + end < after.Count && before[before.Count - 1 - end].IsSameAs(after[after.Count - 1 - end]))
        {
            end++;
        }

        return end;
    }

    private static List<HeadToken> Slice(IReadOnlyList<HeadToken> tokens, int start, int count)
    {
        var slice = new List<HeadToken>();

        for(var i = 0; i < count; i++)
        {
            slice.Add(tokens[start + i]);
        }

        return slice;
    }

    private static string FirstNotStoodFor(IReadOnlyList<HeadToken> tokens, int start, int count, IDeclarationWord word)
    {
        for(var i = 0; i < count; i++)
        {
            if(!word.StandsFor(tokens[start + i].Text))
                return tokens[start + i].Text;
        }

        return null;
    }
}