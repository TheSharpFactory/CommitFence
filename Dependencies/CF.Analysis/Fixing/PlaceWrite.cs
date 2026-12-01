using System.Collections.Generic;

namespace CF.Analysis.Fixing;

/// <summary>
/// What the steps of one place write together: the changes, the tokens declared, the sentences, and the values asked; or
/// the reason a step did not write.
/// </summary>
internal sealed class PlaceWrite
{
    private PlaceWrite(string reason)
    {
        Reason = reason;
        Edits = new List<TextEdit>();
        Added = new List<string>();
        Removed = new List<string>();
        CommentLines = new List<string>();
        Effects = new List<string>();
        Values = new List<WrittenValue>();
        OwnNameProofs = new List<IOwnNameProof>();
    }

    /// <summary>True when every step wrote; false when a step gave a reason.</summary>
    public bool IsWritten
    {
        get
        {
            return Reason == null;
        }
    }

    /// <summary>The reason a step did not write; nothing when all did.</summary>
    public string Reason { get; }

    /// <summary>True when a step wrote the construct as its plain form, so the construct is meant to be gone; false when every step wrote a value.</summary>
    public bool IsPlainForm { get; private set; }

    /// <summary>True when a step rewrote a name, so the name must bind to the same symbol after the fix.</summary>
    public bool RewritesName { get; private set; }

    /// <summary>True when a step rewrote one simple name, which the fixed text must bind to the same symbol.</summary>
    public bool UsesSimpleNameProof { get; private set; }

    /// <summary>The steps that rewrote a name and prove it by themselves.</summary>
    public List<IOwnNameProof> OwnNameProofs { get; }

    /// <summary>The changes of every step.</summary>
    public List<TextEdit> Edits { get; }

    /// <summary>The tokens the steps declare they add.</summary>
    public List<string> Added { get; }

    /// <summary>The tokens the steps declare they remove.</summary>
    public List<string> Removed { get; }

    /// <summary>The lines of comment the steps declare they add.</summary>
    public List<string> CommentLines { get; }

    /// <summary>The sentences of the steps that have one.</summary>
    public List<string> Effects { get; }

    /// <summary>The values the writers were asked to give.</summary>
    public List<WrittenValue> Values { get; }

    /// <summary>Starts a write that has no reason yet.</summary>
    public static PlaceWrite Started()
    {
        return new PlaceWrite(null);
    }

    /// <summary>A write that stopped for this reason.</summary>
    public static PlaceWrite Refused(string reason)
    {
        return new PlaceWrite(reason);
    }

    /// <summary>Notes that a step wrote a construct as its plain form.</summary>
    public void NotePlainForm()
    {
        IsPlainForm = true;
    }

    /// <summary>Notes that a step rewrote a name.</summary>
    public void NoteNameRewritten()
    {
        RewritesName = true;
        UsesSimpleNameProof = true;
    }

    /// <summary>Notes that a step rewrote a name and proves it by itself.</summary>
    /// <param name="proof">The step's own proof.</param>
    public void NoteOwnNameProof(IOwnNameProof proof)
    {
        RewritesName = true;
        OwnNameProofs.Add(proof);
    }

    /// <summary>
    /// Adds what one step wrote. A change identical to one already gathered (the same start, length and new text) counts once;
    /// a step whose every change is one already gathered adds nothing at all, so what it declares is counted once too.
    /// </summary>
    /// <param name="result">What the step answered; it has written.</param>
    public void Add(WriteResult result)
    {
        var gathered = Edits.Count;
        var repeated = 0;

        foreach(var edit in result.Edits)
        {
            if(IsGathered(edit, gathered))
            {
                repeated++;
            }
            else
            {
                Edits.Add(edit);
            }
        }

        if(repeated > 0 && repeated == result.Edits.Count)
            return;

        Added.AddRange(result.AddedTokens);
        Removed.AddRange(result.RemovedTokens);
        CommentLines.AddRange(result.AddedCommentLines);

        if(result.Effect != null)
            Effects.Add(result.Effect);
    }

    private bool IsGathered(TextEdit edit, int count)
    {
        for(var i = 0; i < count; i++)
        {
            var other = Edits[i];

            if(other.Start == edit.Start && other.Length == edit.Length && string.CompareOrdinal(other.NewText, edit.NewText) == 0)
                return true;
        }

        return false;
    }
}