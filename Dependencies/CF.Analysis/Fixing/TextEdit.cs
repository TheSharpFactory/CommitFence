namespace CF.Analysis.Fixing;

/// <summary>
/// One change to a text: the characters from Start for Length are replaced by NewText.
/// </summary>
internal sealed class TextEdit
{
    public TextEdit(int start, int length, string newText)
    {
        Start = start;
        Length = length;
        NewText = newText;
    }

    /// <summary>Where the change starts, counted from 0 in the original text.</summary>
    public int Start { get; }

    /// <summary>How many characters of the original text are replaced.</summary>
    public int Length { get; }

    /// <summary>What replaces them.</summary>
    public string NewText { get; }

    /// <summary>Where the change ends in the original text: the first character it does not replace.</summary>
    public int End
    {
        get
        {
            return Start + Length;
        }
    }

    /// <summary>
    /// Whether the two changes overlap or touch: they share a character or a place, so which comes first is not told.
    /// </summary>
    /// <param name="other">The other change.</param>
    public bool Touches(TextEdit other)
    {
        return Start <= other.End && other.Start <= End;
    }
}