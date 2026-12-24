namespace CF.Core.Code;

/// <summary>
/// One line of a repository's own file that decided part of the rule of a finding, such as the line that turns a check on.
/// </summary>
public sealed class FileRuleOrigin
{
    /// <summary>The file, relative to the repository, with forward slashes.</summary>
    public string File { get; init; }

    /// <summary>The pattern of the section the line is in, as the file writes it, without its brackets.</summary>
    public string Section { get; init; }

    /// <summary>The key, in its usual spelling.</summary>
    public string Key { get; init; }

    /// <summary>The value as the tool reads it, without a comment at the end of the line.</summary>
    public string Value { get; init; }

    /// <summary>The line in the file, from 1.</summary>
    public int Line { get; init; }
}