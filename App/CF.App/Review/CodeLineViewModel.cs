namespace CF.App.Review;

/// <summary>
/// One line of the code around a finding: its number, its coloured runs and whether it is the line that breaks the rule.
/// </summary>
internal sealed class CodeLineViewModel
{
    public CodeLineViewModel(int number, IReadOnlyList<CodeSegment> segments, bool isMarked, bool isBlock)
    {
        Number = number;
        Segments = segments;
        IsBreaking = isMarked;
        IsBlocking = isMarked && isBlock;
        IsWarning = isMarked && !isBlock;
    }

    public int Number { get; }

    /// <summary>
    /// Whether the box shows a second number, the line's number on the copy on disk.
    /// </summary>
    public bool TwoNumbers { get; init; }

    /// <summary>
    /// The number of the line on the copy on disk; nothing for a line that is no longer there.
    /// </summary>
    public int? DiskNumber { get; init; }

    public bool OneNumber
    {
        get { return !TwoNumbers; }
    }

    public string DiskNumberText
    {
        get { return DiskNumber?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty; }
    }

    public IReadOnlyList<CodeSegment> Segments { get; }

    public bool IsBreaking { get; }

    public bool IsBlocking { get; }

    public bool IsWarning { get; }
}
