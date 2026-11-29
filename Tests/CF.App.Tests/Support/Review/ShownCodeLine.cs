namespace CF.App.Tests.Support.Review;

/// <summary>
/// A line of code the screen shows for a finding: its number, its text and whether it is the line of the finding.
/// </summary>
internal sealed record ShownCodeLine
{
    public ShownCodeLine(int number, string text, bool isBreaking)
    {
        Number = number;
        Text = text;
        IsBreaking = isBreaking;
    }

    public int Number { get; }

    public string Text { get; }

    public bool IsBreaking { get; }
}