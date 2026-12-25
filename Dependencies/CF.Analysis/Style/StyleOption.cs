namespace CF.Analysis.Style;

/// <summary>
/// A style check that is on for one source file.
/// </summary>
internal sealed class StyleOption
{
    /// <summary>The ID the check reports under.</summary>
    public string Id { get; init; }

    /// <summary>What the preference asks for.</summary>
    public StylePreference Choice { get; init; }

    /// <summary>The order the modifiers are asked to be in, or null for a check of something else.</summary>
    public ModifierOrder Order { get; init; }

    /// <summary>
    /// Whether the preference's own value ends in ":error", ":warning" or ":suggestion", whichever line the severity
    /// comes from. The SDK then marks a shorter piece of the code.
    /// </summary>
    public bool HasVisibleSuffix { get; init; }

    /// <summary>One of "error", "warning" and "suggestion".</summary>
    public string Severity { get; init; }

    /// <summary>The line that turns the check on.</summary>
    public StyleSetting Preference { get; init; }

    /// <summary>The line the severity comes from: <see cref="Preference" /> itself when its value carries it.</summary>
    public StyleSetting SeveritySource { get; init; }
}