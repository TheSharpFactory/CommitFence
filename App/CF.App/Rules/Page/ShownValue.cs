namespace CF.App.Rules.Page;

/// <summary>
/// A value of a token as it is drawn: the text, and how many more values the list holds that are not drawn (0 when none is left
/// out). A record, so that two with the same values are equal, written with a normal constructor.
/// </summary>
internal readonly record struct ShownValue
{
    public ShownValue(string text, int more)
    {
        Text = text;
        More = more;
    }

    public string Text { get; }

    public int More { get; }
}