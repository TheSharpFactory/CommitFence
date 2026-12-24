namespace CF.Analysis.Style;

/// <summary>
/// A style check that is on for one source file.
/// </summary>
internal sealed class StyleOption
{
    /// <summary>One of "error", "warning" and "suggestion".</summary>
    public string Severity { get; init; }

    /// <summary>The line that turns the check on.</summary>
    public StyleSetting Preference { get; init; }

    /// <summary>The line the severity comes from: <see cref="Preference" /> itself when its value carries it.</summary>
    public StyleSetting SeveritySource { get; init; }
}