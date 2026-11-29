namespace CF.App.Review;

/// <summary>
/// A run of one line of code that has one colour: the name of the colour token, or none for plain code.
/// </summary>
internal readonly record struct CodeSegment
{
    public CodeSegment(string text, string brushName)
    {
        Text = text;
        BrushName = brushName;
    }

    public string Text { get; init; }

    public string BrushName { get; init; }
}