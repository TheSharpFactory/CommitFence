namespace CF.Cli.Console;

/// <summary>
/// How a finished review is reported: the version a SARIF report names, and whether the plain text counts the
/// findings by rule.
/// </summary>
internal sealed class ReviewReportOptions
{
    /// <summary>The version of the product, written in a SARIF report; empty for any other report.</summary>
    public string Version { get; set; }

    /// <summary>Whether the plain text ends with the number of findings of each rule.</summary>
    public bool CountByRule { get; set; }
}