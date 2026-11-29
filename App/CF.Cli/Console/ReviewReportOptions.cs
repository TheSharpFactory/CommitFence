namespace CF.Cli.Console;

/// <summary>
/// How a finished review is reported: the version a SARIF report names, the folder the paths are relative to, and whether
/// the plain text counts the findings by rule.
/// </summary>
internal sealed class ReviewReportOptions
{
    /// <summary>The version of the product, written in a SARIF report; empty for any other report.</summary>
    public string Version { get; set; }

    /// <summary>The repository's folder, which the reported paths are relative to.</summary>
    public string RepositoryFolder { get; set; }

    /// <summary>Whether the plain text ends with the number of findings of each rule.</summary>
    public bool CountByRule { get; set; }
}