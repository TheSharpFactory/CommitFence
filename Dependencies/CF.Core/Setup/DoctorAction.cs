namespace CF.Core.Setup;

/// <summary>An action a face can offer beside a fix.</summary>
public sealed record DoctorAction
{
    /// <summary>
    /// Creates the action.
    /// </summary>
    /// <param name="kind">What to do with the value.</param>
    /// <param name="label">The words to show.</param>
    /// <param name="value">A file path, text to copy, or a web address.</param>
    /// <param name="line">The 1-based line to open, where known.</param>
    public DoctorAction(DoctorActionKind kind, string label, string value, int? line = null)
    {
        Kind = kind;
        Label = label;
        Value = value;
        Line = line;
    }

    /// <summary>What to do with the value.</summary>
    public DoctorActionKind Kind { get; }

    /// <summary>The words to show.</summary>
    public string Label { get; }

    /// <summary>A file path, text to copy, or a web address.</summary>
    public string Value { get; }

    /// <summary>The 1-based line to open, where known.</summary>
    public int? Line { get; }
}