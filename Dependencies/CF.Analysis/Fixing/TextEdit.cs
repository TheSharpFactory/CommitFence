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
}