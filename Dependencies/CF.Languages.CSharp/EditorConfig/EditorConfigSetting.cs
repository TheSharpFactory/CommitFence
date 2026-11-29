namespace CF.Languages.CSharp.EditorConfig;

/// <summary>
/// One dotnet_diagnostic severity line of an .editorconfig: the section it is in, the rule, the value without its
/// comment, the comments that may name the rule, and the line. A record, so that settings are compared by their values.
/// </summary>
internal sealed record EditorConfigSetting
{
    public EditorConfigSetting(string id, int line)
    {
        Id = id;
        Line = line;
    }

    /// <summary>The rule the line sets.</summary>
    public string Id { get; init; }

    /// <summary>The line of the setting in the file, from 1.</summary>
    public int Line { get; init; }

    /// <summary>The pattern of the section the line is in, as the file writes it. Always set.</summary>
    public string Section { get; init; }

    /// <summary>The value, without a comment at the end of the line. Always set.</summary>
    public string Value { get; init; }

    /// <summary>The comment at the end of the line, or null when there is none.</summary>
    public string TrailingComment { get; init; }

    /// <summary>The text of the comment on the line just above, or null when that line is not a comment.</summary>
    public string CommentAbove { get; init; }

    /// <summary>The line of the section's header, from 1.</summary>
    public int Header { get; init; }
}