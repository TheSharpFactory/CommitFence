namespace CF.Analysis.Style;

/// <summary>
/// One EditorConfig line that decided something, so a report can name it.
/// </summary>
internal sealed class StyleSetting
{
    /// <summary>The path of the .editorconfig, as the caller gave it.</summary>
    public string File { get; init; }

    /// <summary>The pattern of the section the line is in, as the file writes it, without its brackets.</summary>
    public string Section { get; init; }

    /// <summary>The key, in its usual spelling.</summary>
    public string Key { get; init; }

    /// <summary>The value as the compiler's parser reads it, without a comment at the end of the line.</summary>
    public string Value { get; init; }

    /// <summary>The line in the file, from 1.</summary>
    public int Line { get; init; }
}